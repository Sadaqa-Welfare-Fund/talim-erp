using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Specifications;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The Cities table against real Postgres — the assessment-criteria shape under a country parent: uniqueness
/// is composite (case-insensitive within the country, free across countries), the FK refuses to delete a
/// country out from under its cities, and the coherence primitive the consumers lean on
/// (<c>ExistsInCountryAsync</c>) proves existence AND parentage in one query without filtering activeness.
/// </summary>
public sealed class CityPersistenceTests : IAsyncLifetime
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

    private static async Task<Country> SeedCountryAsync(SrmDbContext context, string name)
    {
        var country = Country.Create(name, TestCatalogueCode.Next());
        context.Countries.Add(country);
        await context.SaveChangesAsync();
        return country;
    }

    /// <summary>The reason the unique index is composite: the same city name has to be creatable under more
    /// than one country, as two independent rows.</summary>
    [Fact]
    public async Task Same_name_persists_under_two_countries()
    {
        await using var context = CreateContext();
        var kenya = await SeedCountryAsync(context, $"Kenya {Guid.NewGuid():N}");
        var tanzania = await SeedCountryAsync(context, $"Tanzania {Guid.NewGuid():N}");

        context.Cities.AddRange(
            City.Create(kenya.Id, "Springfield"),
            City.Create(tanzania.Id, "Springfield"));

        await context.SaveChangesAsync();

        var stored = await context.Cities
            .Where(c => c.Name == "Springfield" && (c.CountryId == kenya.Id || c.CountryId == tanzania.Id))
            .ToListAsync();

        Assert.Equal(2, stored.Count);
        Assert.Contains(stored, c => c.CountryId == kenya.Id);
        Assert.Contains(stored, c => c.CountryId == tanzania.Id);
    }

    /// <summary>Case-insensitive via the computed <c>NormalizedName</c>: the second row differs only in casing
    /// and the index still refuses it.</summary>
    [Fact]
    public async Task Same_name_twice_under_one_country_violates_the_index_regardless_of_case()
    {
        await using var context = CreateContext();
        var kenya = await SeedCountryAsync(context, $"Kenya {Guid.NewGuid():N}");

        context.Cities.Add(City.Create(kenya.Id, "Mombasa"));
        await context.SaveChangesAsync();

        context.Cities.Add(City.Create(kenya.Id, "MOMBASA"));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    /// <summary>Restrict, not cascade: the delete runs in a fresh context so the DELETE reaches Postgres and
    /// the FK rejects it, instead of EF severing the relationship client-side.</summary>
    [Fact]
    public async Task Deleting_a_country_that_has_cities_is_refused()
    {
        Guid kenyaId;

        await using (var context = CreateContext())
        {
            var kenya = await SeedCountryAsync(context, $"Kenya {Guid.NewGuid():N}");
            kenyaId = kenya.Id;

            context.Cities.Add(City.Create(kenya.Id, "Kisumu"));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var kenya = await context.Countries.SingleAsync(c => c.Id == kenyaId);
            context.Countries.Remove(kenya);

            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
            Assert.Contains("FK_Cities_Countries_CountryId", exception.InnerException?.Message);
        }
    }

    [Fact]
    public async Task List_specification_scopes_to_its_country_and_filters_active_state()
    {
        Guid kenyaId;
        Guid tanzaniaId;

        await using (var context = CreateContext())
        {
            var kenya = await SeedCountryAsync(context, $"Kenya {Guid.NewGuid():N}");
            var tanzania = await SeedCountryAsync(context, $"Tanzania {Guid.NewGuid():N}");
            kenyaId = kenya.Id;
            tanzaniaId = tanzania.Id;

            var retired = City.Create(kenya.Id, "Zeta retired");
            retired.Update("Zeta retired", isActive: false);

            context.Cities.AddRange(
                City.Create(kenya.Id, "Alpha"),
                retired,
                City.Create(tanzania.Id, "Beta"));

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new CityRepository(context);

            var forKenya = await repository.ListAsync(
                new CitiesListSpecification(kenyaId, activeOnly: null), CancellationToken.None);
            Assert.Equal(["Alpha", "Zeta retired"], forKenya.Select(c => c.Name));

            var activeForKenya = await repository.ListAsync(
                new CitiesListSpecification(kenyaId, activeOnly: true), CancellationToken.None);
            Assert.Equal(["Alpha"], activeForKenya.Select(c => c.Name));

            var forTanzania = await repository.ListAsync(
                new CitiesListSpecification(tanzaniaId, activeOnly: null), CancellationToken.None);
            Assert.Equal(["Beta"], forTanzania.Select(c => c.Name));

            // The directory's unscoped projection: every country's cities at once, active-only, each row still
            // carrying the CountryId the client groups by.
            var directory = await repository.ListAsync(
                new AllCitiesSpecification(activeOnly: true), CancellationToken.None);
            var seeded = directory.Where(c => c.CountryId == kenyaId || c.CountryId == tanzaniaId).ToList();
            Assert.Equal(["Alpha", "Beta"], seeded.Select(c => c.Name));
            Assert.DoesNotContain(seeded, c => !c.IsActive);
        }
    }

    /// <summary>One query proving existence AND parentage — true only for the (city, its own country) pair,
    /// and deliberately blind to activeness: a retired city keeps validating on the records that hold it.</summary>
    [Fact]
    public async Task ExistsInCountry_proves_parentage_and_ignores_activeness()
    {
        Guid kenyaId;
        Guid tanzaniaId;
        Guid retiredNairobiId;

        await using (var context = CreateContext())
        {
            var kenya = await SeedCountryAsync(context, $"Kenya {Guid.NewGuid():N}");
            var tanzania = await SeedCountryAsync(context, $"Tanzania {Guid.NewGuid():N}");
            kenyaId = kenya.Id;
            tanzaniaId = tanzania.Id;

            var nairobi = City.Create(kenya.Id, "Nairobi");
            nairobi.Update("Nairobi", isActive: false);
            retiredNairobiId = nairobi.Id;

            context.Cities.Add(nairobi);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new CityRepository(context);

            Assert.True(await repository.ExistsInCountryAsync(retiredNairobiId, kenyaId, CancellationToken.None));
            Assert.False(await repository.ExistsInCountryAsync(retiredNairobiId, tanzaniaId, CancellationToken.None));
            Assert.False(await repository.ExistsInCountryAsync(Guid.NewGuid(), kenyaId, CancellationToken.None));
        }
    }
}
