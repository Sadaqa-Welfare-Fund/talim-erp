using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.Countries;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;
using Talim.Erp.Srm.Domain.Partners;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;
using Talim.Erp.Srm.Infrastructure.Persistence;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Round-trips a Partner through a real Postgres instance to prove the EF mapping — the catalogue join
/// tables (reference-by-id with FKs), jsonb converters (red flags, bank accounts), the OwnsOne address, the
/// single-value VOs and the SmartEnum columns — persist and re-hydrate correctly.
/// </summary>
public sealed class PartnerPersistenceTests : IAsyncLifetime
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
    public async Task Partner_RoundTrips_CatalogueLinksAndValueObjects()
    {
        Guid id;
        Guid auId;
        Guid auCityId;
        Guid keId;
        Guid eduId;
        Guid ngoId;

        await using (var context = CreateContext())
        {
            var au = Country.Create("Genovia", TestCatalogueCode.Next());
            var auCity = City.Create(au.Id, $"City-{Guid.NewGuid():N}");
            var ke = Country.Create("Freedonia", TestCatalogueCode.Next());
            var keCity = City.Create(ke.Id, $"City-{Guid.NewGuid():N}");
            var edu = ProgramArea.Create("Education");
            var ngo = PartnerType.Create("NGO");
            context.Countries.AddRange(au, ke);
            context.Cities.AddRange(auCity, keCity);
            context.ProgramAreas.Add(edu);
            context.PartnerTypes.Add(ngo);
            await context.SaveChangesAsync();
            auId = au.Id;
            auCityId = auCity.Id;
            keId = ke.Id;
            eduId = edu.Id;
            ngoId = ngo.Id;

            var address = Address.Create("1 George St", null, auCityId, "NSW", "2000", auId);
            var partner = PartnerAggregate.Create(
                "Acme Relief", Now, ngoId,
                EmailAddress.Create("hi@acme.org"), PhoneNumber.Create("+61400000000"), address);

            partner.SetContactDetails(
                EmailAddress.Create("hi@acme.org"), PhoneNumber.Create("+61400000000"), address, "acme.org");
            partner.SetPartnerType(ngoId);
            partner.SetAssessmentScore(3.00m, Now);
            partner.SetAssessment("Strong in education", null);
            partner.SetCountries(new[] { auId, keId });
            partner.SetProgramAreaJudgements(new[] { ProgramAreaAssignment.Create(eduId, ProgramAreaRole.RecommendedFor) });
            partner.ReplaceBankAccounts(new[]
            {
                BankAccount.Create("111", "Acme", "NAB", isOfficial: true),
                BankAccount.Create("222", "Acme", "CBA", isOfficial: true),
            });

            context.Partners.Add(partner);
            await context.SaveChangesAsync();
            id = partner.Id;
        }

        await using (var context = CreateContext())
        {
            var loaded = await context.Partners
                .Include(p => p.Countries)
                .Include(p => p.ProgramAreas)
                .FirstOrDefaultAsync(p => p.Id == id);

            Assert.NotNull(loaded);
            Assert.Equal("Acme Relief", loaded!.Name);
            Assert.Equal(ngoId, loaded.PartnerTypeId);
            Assert.Equal(PartnerStatus.Draft, loaded.Status);
            Assert.Equal(RiskLevel.Medium, loaded.RiskLevel);

            Assert.Equal("hi@acme.org", loaded.Email!.Value);
            Assert.Equal("+61400000000", loaded.Phone!.Value);

            Assert.Equal(auCityId, loaded.Address!.CityId);
            Assert.Equal("NSW", loaded.Address.State);
            Assert.Equal(auId, loaded.Address.CountryId);

            // Catalogue references (join tables) round-trip as ids.
            Assert.Equal(2, loaded.CountryIds.Count);
            Assert.Contains(auId, loaded.CountryIds);
            Assert.Contains(keId, loaded.CountryIds);
            Assert.Contains(loaded.ProgramAreaJudgements, p => p.ProgramAreaId == eduId && p.Role == ProgramAreaRole.RecommendedFor);

            // jsonb bank accounts — invariant "one official" survives the round-trip
            Assert.Equal(2, loaded.BankAccounts.Count);
            Assert.Single(loaded.BankAccounts, a => a.IsOfficial);
            Assert.Equal("222", loaded.BankAccounts.Single(a => a.IsOfficial).AccountNo);
        }
    }

    [Fact]
    public async Task Partner_WithNoPhoneAndNoAddress_RoundTripsAsAbsent()
    {
        Guid id;

        await using (var context = CreateContext())
        {
            var ngo = PartnerType.Create("NGO");
            context.PartnerTypes.Add(ngo);
            await context.SaveChangesAsync();

            var partner = PartnerAggregate.Create(
                "Bare Partner", Now, ngo.Id, EmailAddress.Create("hi@bare.org"), null, null);

            context.Partners.Add(partner);
            await context.SaveChangesAsync();
            id = partner.Id;
        }

        await using (var context = CreateContext())
        {
            var loaded = await context.Partners.FirstOrDefaultAsync(p => p.Id == id);

            Assert.NotNull(loaded);
            Assert.Null(loaded!.Phone);
            // The assertion this change's mapping turns on: EF must answer null for the navigation, not hand
            // back an Address whose Line1 is null. The value object kept its invariants for exactly this — an
            // all-null Address would make "no address" and "an address nobody finished" the same thing.
            Assert.Null(loaded.Address);
        }
    }

    [Fact]
    public async Task Partner_WithAddressButNoCity_RoundTripsThePartialAddress()
    {
        Guid id;

        await using (var context = CreateContext())
        {
            var country = Country.Create("Genovia", TestCatalogueCode.Next());
            var ngo = PartnerType.Create("NGO");
            context.Countries.Add(country);
            context.PartnerTypes.Add(ngo);
            await context.SaveChangesAsync();

            var address = Address.Create("1 George St", null, null, "NSW", "2000", country.Id);
            var partner = PartnerAggregate.Create(
                "Cityless Partner", Now, ngo.Id, EmailAddress.Create("hi@cityless.org"),
                PhoneNumber.Create("+61400000000"), address);

            context.Partners.Add(partner);
            await context.SaveChangesAsync();
            id = partner.Id;
        }

        await using (var context = CreateContext())
        {
            var loaded = await context.Partners.FirstOrDefaultAsync(p => p.Id == id);

            Assert.NotNull(loaded?.Address);
            // The rule is one-directional, and this is the direction that is allowed: a country with no city.
            Assert.Null(loaded!.Address!.CityId);
            Assert.Equal("1 George St", loaded.Address.Line1);
            Assert.Equal("2000", loaded.Address.PostalCode);
        }
    }

    [Fact]
    public async Task Partner_AddressCanBeClearedByAnUpdate()
    {
        Guid id;

        await using (var context = CreateContext())
        {
            var country = Country.Create("Genovia", TestCatalogueCode.Next());
            var ngo = PartnerType.Create("NGO");
            context.Countries.Add(country);
            context.PartnerTypes.Add(ngo);
            await context.SaveChangesAsync();

            var address = Address.Create("1 George St", null, null, "NSW", "2000", country.Id);
            var partner = PartnerAggregate.Create(
                "Fickle Partner", Now, ngo.Id, EmailAddress.Create("hi@fickle.org"),
                PhoneNumber.Create("+61400000000"), address);
            context.Partners.Add(partner);
            await context.SaveChangesAsync();
            id = partner.Id;
        }

        await using (var context = CreateContext())
        {
            var loaded = await context.Partners.FirstOrDefaultAsync(p => p.Id == id);
            loaded!.SetContactDetails(loaded.Email, null, null, null);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var loaded = await context.Partners.FirstOrDefaultAsync(p => p.Id == id);

            Assert.Null(loaded!.Address);
            Assert.Null(loaded.Phone);
        }
    }
}
