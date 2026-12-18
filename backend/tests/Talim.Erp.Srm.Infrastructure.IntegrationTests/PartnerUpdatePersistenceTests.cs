using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.Countries;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;
using Talim.Erp.Srm.Domain.Partners;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;
using Talim.Erp.Srm.Infrastructure.Persistence;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Round-trips a full-replace (the focused <see cref="PartnerAggregate"/> setters an Update slice calls)
/// through real Postgres to prove the mutation persists: the catalogue join-table links and jsonb bank
/// accounts are replaced (not appended), the optional fields clear, and lifecycle state (status) is untouched.
/// </summary>
public sealed class PartnerUpdatePersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    [Fact]
    public async Task Update_ReplacesProfile_AndLeavesStatusUntouched()
    {
        Guid id;
        Guid auId;
        Guid keId;
        Guid sydneyId;
        Guid healthId;
        Guid govId;

        await using (var context = CreateContext())
        {
            var au = Country.Create("Genovia", TestCatalogueCode.Next());
            var ke = Country.Create("Freedonia", TestCatalogueCode.Next());
            var edu = ProgramArea.Create("Education");
            var health = ProgramArea.Create("Health");
            var ngo = PartnerType.Create("NGO");
            var gov = PartnerType.Create("Government Agency");
            var compliance = RedFlag.Create("Compliance Issue");
            context.Countries.AddRange(au, ke);
            context.ProgramAreas.AddRange(edu, health);
            context.PartnerTypes.AddRange(ngo, gov);
            context.RedFlags.Add(compliance);
            await context.SaveChangesAsync();
            auId = au.Id;
            keId = ke.Id;
            healthId = health.Id;
            govId = gov.Id;
            sydneyId = await PartnerTestData.SeedCityAsync(context, au.Id, "Sydney");

            var partner = PartnerTestData.ValidPartner(au.Id, sydneyId, ngo.Id, "Acme Relief", Now);
            partner.SetContactDetails(
                EmailAddress.Create("hi@acme.org"), PhoneNumber.Create("+61400000000"),
                Address.Create("1 George St", null, sydneyId, "NSW", "2000", au.Id), "acme.org");
            partner.SetPartnerType(ngo.Id);
            partner.SetAssessmentScore(3.00m, Now);
            partner.SetAssessment("Watch the reporting", new[] { compliance.Id });
            partner.SetCountries(new[] { au.Id, ke.Id });
            partner.SetProgramAreaJudgements(new[] { ProgramAreaAssignment.Create(edu.Id, ProgramAreaRole.RecommendedFor) });
            partner.ReplaceBankAccounts(new[] { BankAccount.Create("111", "Acme", "NAB", isOfficial: true) });
            partner.Activate(Now); // Draft -> Active, so we can assert status survives the update
            context.Partners.Add(partner);
            await context.SaveChangesAsync();
            id = partner.Id;
        }

        await using (var context = CreateContext())
        {
            var partner = await context.Partners
                .Include(p => p.Countries)
                .Include(p => p.ProgramAreas)
                .Include(p => p.RedFlags)
                .FirstAsync(p => p.Id == id);

            // Full replace through the focused setters — website omitted -> cleared; required core stays.
            partner.Rename("Acme Global");
            partner.SetContactDetails(
                EmailAddress.Create("hi@acme.org"), PhoneNumber.Create("+61400000000"),
                Address.Create("1 George St", null, sydneyId, "NSW", "2000", auId), null);
            partner.SetPartnerType(govId);
            partner.SetAssessmentScore(2.00m, Now);
            partner.SetAssessment(null, null);
            partner.SetCountries(new[] { keId });
            partner.SetProgramAreaJudgements(new[] { ProgramAreaAssignment.Create(healthId, ProgramAreaRole.RecommendedFor) });
            partner.ReplaceBankAccounts(new[] { BankAccount.Create("999", "Acme", "ANZ", isOfficial: true) });

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var loaded = await context.Partners
                .Include(p => p.Countries)
                .Include(p => p.ProgramAreas)
                .Include(p => p.RedFlags)
                .FirstAsync(p => p.Id == id);

            Assert.Equal("Acme Global", loaded.Name);
            Assert.Equal(govId, loaded.PartnerTypeId);
            Assert.Equal(RiskLevel.High, loaded.RiskLevel);

            Assert.Null(loaded.Website);
            Assert.Equal("hi@acme.org", loaded.Email.Value);
            Assert.NotNull(loaded.Address);

            // Catalogue links replaced, not appended.
            Assert.Equal(new[] { keId }, loaded.CountryIds);
            // The update passed no red flags, so the link rows are gone — cleared, not retained.
            Assert.Empty(loaded.RedFlagIds);
            Assert.Contains(loaded.ProgramAreaJudgements, p => p.ProgramAreaId == healthId && p.Role == ProgramAreaRole.RecommendedFor);
            Assert.Single(loaded.ProgramAreaJudgements);

            var account = Assert.Single(loaded.BankAccounts);
            Assert.Equal("999", account.AccountNo);

            Assert.Equal(PartnerStatus.Active, loaded.Status);
        }
    }

    /// <summary>
    /// The profile and the compliance endpoints write disjoint slices of one aggregate. A unit test on the
    /// in-memory aggregate would pass even if EF wrote the whole graph wrong, so this pins it against real
    /// Postgres: apply each surface in its own context, reload, and assert neither erased the other's rows.
    /// </summary>
    [Fact]
    public async Task ProfileAndCompliance_DoNotClobberEachOther()
    {
        Guid id;
        Guid keId;
        Guid nairobiId;
        Guid healthId;
        Guid govId;
        Guid complianceFlagId;

        await using (var context = CreateContext())
        {
            var au = Country.Create("Genovia", TestCatalogueCode.Next());
            var ke = Country.Create("Freedonia", TestCatalogueCode.Next());
            var edu = ProgramArea.Create("Education");
            var health = ProgramArea.Create("Health");
            var ngo = PartnerType.Create("NGO");
            var gov = PartnerType.Create("Government Agency");
            var complianceFlag = RedFlag.Create("Compliance Issue");
            context.Countries.AddRange(au, ke);
            context.ProgramAreas.AddRange(edu, health);
            context.PartnerTypes.AddRange(ngo, gov);
            context.RedFlags.Add(complianceFlag);
            await context.SaveChangesAsync();
            keId = ke.Id;
            healthId = health.Id;
            govId = gov.Id;
            complianceFlagId = complianceFlag.Id;
            var auCityId = await PartnerTestData.SeedCityAsync(context, au.Id, "Sydney");
            nairobiId = await PartnerTestData.SeedCityAsync(context, ke.Id, "Nairobi");

            var partner = PartnerTestData.ValidPartner(au.Id, auCityId, ngo.Id, "Acme Relief", Now);
            partner.SetServedProgramAreas(new[] { edu.Id });
            partner.SetCountries(new[] { au.Id });
            context.Partners.Add(partner);
            await context.SaveChangesAsync();
            id = partner.Id;
        }

        // The compliance endpoint's calls, in their own transaction.
        await using (var context = CreateContext())
        {
            var partner = await LoadAsync(context, id);
            partner.SetAssessmentScore(1.00m, Now);
            partner.SetAssessment("Repeated audit findings", new[] { complianceFlagId });
            partner.SetProgramAreaJudgements(new[] { ProgramAreaAssignment.Create(healthId, ProgramAreaRole.AvoidFor) });
            partner.SetDueDiligenceStatus(DueDiligenceStatus.Approved, Now, null);
            await context.SaveChangesAsync();
        }

        // The profile endpoint's calls, in another. It clears everything it owns — and must clear nothing else.
        await using (var context = CreateContext())
        {
            var partner = await LoadAsync(context, id);
            partner.Rename("Acme Global");
            partner.SetContactDetails(
                EmailAddress.Create("ops@acme.org"), PhoneNumber.Create("+61400000000"),
                Address.Create("1 George St", null, nairobiId, "NSW", "2000", keId), null);
            partner.SetPartnerType(govId);
            partner.SetCountries(new[] { keId });
            partner.SetServedProgramAreas(null);
            partner.ReplaceBankAccounts(null);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var loaded = await LoadAsync(context, id);

            // The profile moved.
            Assert.Equal("Acme Global", loaded.Name);
            Assert.Equal(govId, loaded.PartnerTypeId);
            Assert.Equal(new[] { keId }, loaded.CountryIds);
            Assert.Empty(loaded.ServedProgramAreaIds);

            // The assessment survived a profile save that cleared every field it owns.
            Assert.Equal(RiskLevel.Critical, loaded.RiskLevel);
            Assert.Equal("Repeated audit findings", loaded.RecommendationSummary);
            Assert.Equal(new[] { complianceFlagId }, loaded.RedFlagIds);
            Assert.Single(loaded.ProgramAreaJudgements, p => p.ProgramAreaId == healthId && p.Role == ProgramAreaRole.AvoidFor);
            Assert.Equal(DueDiligenceStatus.Approved, loaded.DueDiligenceStatus);
        }
    }

    private static Task<PartnerAggregate> LoadAsync(SrmDbContext context, Guid id) =>
        context.Partners
            .Include(p => p.Countries)
            .Include(p => p.ProgramAreas)
            .Include(p => p.RedFlags)
            .FirstAsync(p => p.Id == id);
}
