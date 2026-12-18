using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Interceptors;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Seed = Talim.Erp.Srm.Infrastructure.Persistence.Migrations.SeedReferenceCatalogues;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The reference-catalogue seed runs once, at startup, against whatever production already holds — including
/// rows the curation UI hides (retired). These tests pin the two things that matter: an empty database ends up
/// with the complete catalogue, and a database that already has conflicting rows migrates without throwing and
/// without touching them.
/// </summary>
public sealed class SeedReferenceCataloguesMigrationTests : IAsyncLifetime
{
    /// <summary>The migration immediately before the seed — the state production is in when it deploys.</summary>
    private const string PreviousMigration = "20260916022846_MakePartnerContactOptionalAndEnforceUniqueName";

    private const string Marker = Seed.CreatedByMarker;

    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public Task InitializeAsync() => _db.StartAsync();

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql(_db.GetConnectionString())
            .AddInterceptors(
                new SoftDeleteInterceptor(new StubCurrentUser(null), new FixedClock(Now)),
                new AuditableEntityInterceptor(new StubCurrentUser(null), new FixedClock(Now)))
            .Options);

    [Fact]
    public async Task An_empty_database_gets_the_complete_catalogue_active_and_marked()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var countries = await context.Countries.AsNoTracking().ToListAsync();
        var currencies = await context.Currencies.AsNoTracking().ToListAsync();
        var languages = await context.Languages.AsNoTracking().ToListAsync();

        Assert.Equal(195, countries.Count);
        Assert.Equal(153, currencies.Count);
        Assert.Equal(73, languages.Count);

        Assert.All(countries, c => Assert.True(c.IsActive && c.CreatedBy == Marker));
        Assert.All(currencies, c => Assert.True(c.IsActive && c.CreatedBy == Marker));
        Assert.All(languages, l => Assert.True(l.IsActive && l.CreatedBy == Marker));

        // The database holds exactly the migration's arrays — no row dropped, none invented.
        Assert.Equal(
            Seed.Countries.Select(r => (r.Code, r.Name)).Order(),
            countries.Select(c => (c.Code, c.Name)).Order());
        Assert.Equal(
            Seed.Currencies.Select(r => (r.Code, r.Name)).Order(),
            currencies.Select(c => (c.Code, c.Name)).Order());
        Assert.Equal(Seed.Languages.Order(), languages.Select(l => l.Name).Order());

        // Rows production already holds keep production's exact names, so every environment agrees with it.
        Assert.Equal("Turkey", countries.Single(c => c.Code == "TUR").Name);
        Assert.Equal("British Pound Sterling", currencies.Single(c => c.Code == "GBP").Name);
    }

    [Fact]
    public async Task Existing_conflicting_rows_win_and_are_left_untouched()
    {
        await using (var context = CreateContext())
        {
            await context.GetService<IMigrator>().MigrateAsync(PreviousMigration);

            // Each one blocks a different seed row through a different unique index.
            var albania = Country.Create("albania", TestCatalogueCode.Next(), isActive: false); // NormalizedName
            var angola = Country.Create("Old Angola", "AGO", isActive: false);                 // Code
            var dirham = Currency.Create("AED", "Old Dirham", isActive: false);                // Code
            var arabic = Language.Create("arabic", isActive: false);                           // NormalizedName
            context.AddRange(albania, angola, dirham, arabic);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            await context.Database.MigrateAsync();
        }

        await using var verify = CreateContext();

        var albaniaRow = await verify.Countries.AsNoTracking().SingleAsync(c => c.Name.ToLower() == "albania");
        Assert.Equal("albania", albaniaRow.Name);
        Assert.False(albaniaRow.IsActive);
        Assert.Null(albaniaRow.CreatedBy);
        Assert.False(await verify.Countries.AnyAsync(c => c.Code == "ALB"));

        var angolaRow = await verify.Countries.AsNoTracking().SingleAsync(c => c.Code == "AGO");
        Assert.Equal("Old Angola", angolaRow.Name);
        Assert.False(angolaRow.IsActive);
        Assert.False(await verify.Countries.AnyAsync(c => c.Name == "Angola"));

        var dirhamRow = await verify.Currencies.AsNoTracking().SingleAsync(c => c.Code == "AED");
        Assert.Equal("Old Dirham", dirhamRow.Name);
        Assert.False(dirhamRow.IsActive);

        var arabicRow = await verify.Languages.AsNoTracking().SingleAsync(l => l.Name.ToLower() == "arabic");
        Assert.Equal("arabic", arabicRow.Name);
        Assert.False(arabicRow.IsActive);

        // Everything else still arrived: the conflicts skip rows, they do not abort the statement.
        Assert.Equal(195, await verify.Countries.CountAsync());
        Assert.Equal(153, await verify.Currencies.CountAsync());
        Assert.Equal(73, await verify.Languages.CountAsync());
    }

    private sealed class StubCurrentUser(string? userId) : ICurrentUserProvider
    {
        public string? UserId => userId;
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
