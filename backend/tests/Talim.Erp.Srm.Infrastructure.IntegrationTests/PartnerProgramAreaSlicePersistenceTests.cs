using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Catalogues.Countries;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The two program-area slices share one join table, discriminated by the Role column, and each setter clears
/// only its own rows. That the clear is scoped — and that EF turns it into a DELETE of exactly those rows rather
/// than orphaning or wiping the lot — is the mechanism the whole split rests on, and it is EF behaviour rather
/// than a decision anyone made. A unit test on the in-memory collection would pass even if EF got it wrong, so
/// this rounds through real Postgres.
/// </summary>
public sealed class PartnerProgramAreaSlicePersistenceTests : IAsyncLifetime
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
    public async Task Replacing_one_slice_leaves_the_other_slice_persisted()
    {
        Guid id;
        Guid educationId;
        Guid healthId;

        await using (var context = CreateContext())
        {
            var au = Country.Create("Genovia", TestCatalogueCode.Next());
            var auCity = City.Create(au.Id, $"City-{Guid.NewGuid():N}");
            var ngo = PartnerType.Create("NGO");
            var education = ProgramArea.Create("Education");
            var health = ProgramArea.Create("Health");
            context.Countries.Add(au);
            context.Cities.Add(auCity);
            context.PartnerTypes.Add(ngo);
            context.ProgramAreas.AddRange(education, health);
            await context.SaveChangesAsync();
            educationId = education.Id;
            healthId = health.Id;

            var partner = PartnerTestData.ValidPartner(au.Id, auCity.Id, ngo.Id, "Acme Relief", Now);
            partner.SetServedProgramAreas(new[] { educationId });
            partner.SetProgramAreaJudgements(new[]
            {
                ProgramAreaAssignment.Create(educationId, ProgramAreaRole.AvoidFor),
            });
            context.Partners.Add(partner);
            await context.SaveChangesAsync();
            id = partner.Id;
        }

        // Replace only the served areas. The judgement must survive in the database, not just in memory.
        await using (var context = CreateContext())
        {
            var partner = await context.Partners.Include(p => p.ProgramAreas).FirstAsync(p => p.Id == id);
            partner.SetServedProgramAreas(new[] { healthId });
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var loaded = await context.Partners.Include(p => p.ProgramAreas).FirstAsync(p => p.Id == id);

            Assert.Equal(new[] { healthId }, loaded.ServedProgramAreaIds);
            Assert.Contains(
                ProgramAreaAssignment.Create(educationId, ProgramAreaRole.AvoidFor), loaded.ProgramAreaJudgements);
        }

        // Now replace only the judgements. The served area must survive.
        await using (var context = CreateContext())
        {
            var partner = await context.Partners.Include(p => p.ProgramAreas).FirstAsync(p => p.Id == id);
            partner.SetProgramAreaJudgements(new[]
            {
                ProgramAreaAssignment.Create(healthId, ProgramAreaRole.RecommendedFor),
            });
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var loaded = await context.Partners.Include(p => p.ProgramAreas).FirstAsync(p => p.Id == id);

            Assert.Equal(new[] { healthId }, loaded.ServedProgramAreaIds);
            Assert.Equal(
                new[] { ProgramAreaAssignment.Create(healthId, ProgramAreaRole.RecommendedFor) },
                loaded.ProgramAreaJudgements);
        }
    }

    [Fact]
    public async Task Clearing_the_judgements_deletes_only_their_rows()
    {
        Guid id;
        Guid educationId;

        await using (var context = CreateContext())
        {
            var au = Country.Create("Genovia", TestCatalogueCode.Next());
            var auCity = City.Create(au.Id, $"City-{Guid.NewGuid():N}");
            var ngo = PartnerType.Create("NGO");
            var education = ProgramArea.Create("Education");
            context.Countries.Add(au);
            context.Cities.Add(auCity);
            context.PartnerTypes.Add(ngo);
            context.ProgramAreas.Add(education);
            await context.SaveChangesAsync();
            educationId = education.Id;

            var partner = PartnerTestData.ValidPartner(au.Id, auCity.Id, ngo.Id, "Acme Relief", Now);
            partner.SetServedProgramAreas(new[] { educationId });
            partner.SetProgramAreaJudgements(new[]
            {
                ProgramAreaAssignment.Create(educationId, ProgramAreaRole.CautionFor),
            });
            context.Partners.Add(partner);
            await context.SaveChangesAsync();
            id = partner.Id;
        }

        await using (var context = CreateContext())
        {
            var partner = await context.Partners.Include(p => p.ProgramAreas).FirstAsync(p => p.Id == id);
            partner.SetProgramAreaJudgements(null);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var loaded = await context.Partners.Include(p => p.ProgramAreas).FirstAsync(p => p.Id == id);

            Assert.Empty(loaded.ProgramAreaJudgements);
            Assert.Equal(new[] { educationId }, loaded.ServedProgramAreaIds);
        }
    }
}
