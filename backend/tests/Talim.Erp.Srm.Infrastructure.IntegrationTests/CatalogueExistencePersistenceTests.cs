using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Catalogues.Countries;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Languages;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Exercises the catalogue existence checks against real Postgres. They resolve a whole set in one count
/// query, so the interesting cases are the ones where a count can lie: duplicates (must be collapsed before
/// comparing) and the empty set (nothing to verify, vacuously true).
/// </summary>
public sealed class CatalogueExistencePersistenceTests : IAsyncLifetime
{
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
    public async Task AllExistAsync_resolves_a_set_in_one_query()
    {
        Guid auId;
        Guid keId;

        await using (var context = CreateContext())
        {
            var au = Country.Create("Genovia", TestCatalogueCode.Next());
            var auCity = City.Create(au.Id, $"City-{Guid.NewGuid():N}");
            var ke = Country.Create("Freedonia", TestCatalogueCode.Next());
            var keCity = City.Create(ke.Id, $"City-{Guid.NewGuid():N}");
            context.Countries.AddRange(au, ke);
            context.Cities.AddRange(auCity, keCity);
            await context.SaveChangesAsync();
            auId = au.Id;
            keId = ke.Id;
        }

        await using (var context = CreateContext())
        {
            var repository = new CountryRepository(context);

            Assert.True(await repository.AllExistAsync([auId, keId], CancellationToken.None));
            Assert.False(await repository.AllExistAsync([auId, Guid.NewGuid()], CancellationToken.None));
            Assert.False(await repository.AllExistAsync([Guid.NewGuid()], CancellationToken.None));

            // Empty set: nothing to verify. "Required" is the caller's stateless validation, not this check.
            Assert.True(await repository.AllExistAsync([], CancellationToken.None));

            // A duplicated id must be collapsed before the count comparison — otherwise 1 row found vs 2
            // ids supplied reads as "unknown id" and rejects a perfectly valid request.
            Assert.True(await repository.AllExistAsync([auId, auId], CancellationToken.None));
        }
    }

    [Fact]
    public async Task AllExistAsync_covers_languages_and_program_areas()
    {
        Guid enId;
        Guid eduId;

        await using (var context = CreateContext())
        {
            var en = Language.Create("Elvish");
            var edu = ProgramArea.Create("Education");
            context.Languages.Add(en);
            context.ProgramAreas.Add(edu);
            await context.SaveChangesAsync();
            enId = en.Id;
            eduId = edu.Id;
        }

        await using (var context = CreateContext())
        {
            var languages = new LanguageRepository(context);
            Assert.True(await languages.AllExistAsync([enId], CancellationToken.None));
            Assert.False(await languages.AllExistAsync([enId, Guid.NewGuid()], CancellationToken.None));

            var programAreas = new ProgramAreaRepository(context);
            Assert.True(await programAreas.AllExistAsync([eduId], CancellationToken.None));
            Assert.False(await programAreas.AllExistAsync([Guid.NewGuid()], CancellationToken.None));
        }
    }

    [Fact]
    public async Task AllExistAsync_covers_red_flags()
    {
        Guid complianceId;

        await using (var context = CreateContext())
        {
            var compliance = RedFlag.Create("Compliance Issue");
            context.RedFlags.Add(compliance);
            await context.SaveChangesAsync();
            complianceId = compliance.Id;
        }

        await using (var context = CreateContext())
        {
            var repository = new RedFlagRepository(context);

            Assert.True(await repository.AllExistAsync([complianceId], CancellationToken.None));
            Assert.False(await repository.AllExistAsync([complianceId, Guid.NewGuid()], CancellationToken.None));
            Assert.True(await repository.AllExistAsync([], CancellationToken.None));
            Assert.True(await repository.AllExistAsync([complianceId, complianceId], CancellationToken.None));
        }
    }

    [Fact]
    public async Task ExistsAsync_answers_for_a_single_partner_type()
    {
        Guid ngoId;

        await using (var context = CreateContext())
        {
            var ngo = PartnerType.Create("NGO");
            context.PartnerTypes.Add(ngo);
            await context.SaveChangesAsync();
            ngoId = ngo.Id;
        }

        await using (var context = CreateContext())
        {
            var repository = new PartnerTypeRepository(context);

            Assert.True(await repository.ExistsAsync(ngoId, CancellationToken.None));
            Assert.False(await repository.ExistsAsync(Guid.NewGuid(), CancellationToken.None));
        }
    }
}
