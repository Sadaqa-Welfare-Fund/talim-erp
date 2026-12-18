using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Interceptors;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The backfill's SQL CASE is a second expression of <see cref="RiskLevel.ForScore"/> — the one duplication the
/// design otherwise refuses. This test is the whole mitigation: it asserts the two agree row by row, so a
/// divergence fails here rather than quietly producing a wrong risk level in production.
/// </summary>
public sealed class PartnerRiskLevelBackfillTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 8, 22, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Every band, both sides of every boundary, plus the absent case.</summary>
    private static readonly decimal?[] Scores =
        [null, 1.00m, 1.99m, 2.00m, 2.99m, 3.00m, 3.99m, 4.00m, 4.30m, 5.00m];

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql(_db.GetConnectionString())
            .AddInterceptors(
                new SoftDeleteInterceptor(new StubCurrentUser(null), new FixedClock(Now)),
                new AuditableEntityInterceptor(new StubCurrentUser(null), new FixedClock(Now)))
            .Options);

    [Fact]
    public async Task The_backfill_statement_agrees_with_ForScore_for_every_band()
    {
        await using var context = CreateContext();

        var country = Country.Create($"Kenya-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var city = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var type = PartnerType.Create($"NGO-{Guid.NewGuid():N}");
        context.Countries.Add(country);
        context.Cities.Add(city);
        context.PartnerTypes.Add(type);
        await context.SaveChangesAsync();

        var expected = new Dictionary<Guid, RiskLevel>();
        foreach (var score in Scores)
        {
            var partner = PartnerTestData.ValidPartner(country.Id, city.Id, type.Id, $"P-{Guid.NewGuid():N}");
            partner.SetAssessmentScore(score, Now);
            context.Partners.Add(partner);
            expected[partner.Id] = RiskLevel.ForScore(score);
        }

        await context.SaveChangesAsync();

        // Scramble every stored level first, so a passing assertion proves the statement wrote the value
        // rather than that the derivation had already left the right one there.
        await context.Database.ExecuteSqlRawAsync("""UPDATE "Partners" SET "RiskLevel" = 'Critical';""");

        await context.Database.ExecuteSqlRawAsync(BackfillSql);

        context.ChangeTracker.Clear();
        var actual = await context.Partners.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.RiskLevel);

        foreach (var (id, level) in expected)
        {
            Assert.Equal(level, actual[id]);
        }
    }

    /// <summary>Kept identical to the migration's statement. If you edit one, edit the other.</summary>
    private const string BackfillSql =
        """
        UPDATE "Partners" SET "RiskLevel" = CASE
          WHEN "AssessmentScore" IS NULL THEN 'Unassessed'
          WHEN "AssessmentScore" >= 4.0  THEN 'Low'
          WHEN "AssessmentScore" >= 3.0  THEN 'Medium'
          WHEN "AssessmentScore" >= 2.0  THEN 'High'
          ELSE 'Critical' END;
        """;

    private sealed class StubCurrentUser(string? userId) : ICurrentUserProvider
    {
        public string? UserId => userId;
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
