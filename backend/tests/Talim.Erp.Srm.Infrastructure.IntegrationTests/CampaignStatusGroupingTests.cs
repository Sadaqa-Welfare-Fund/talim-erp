using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Campaigns.Enums;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using CampaignAggregate = Talim.Erp.Srm.Domain.Campaigns.Aggregates.Campaign;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The translation guarantee the statistics endpoint rests on: <c>Status</c> is a SmartEnum persisted through a
/// value converter (name, never ordinal), and grouping by it has to become a SQL <c>GROUP BY</c> on that column.
/// Equality already translates — the list specification filters on it — but grouping is a different translation
/// path, and a fallback there would count rows in memory after loading the table, silently and at scale.
/// So this asserts both halves: the shape of the SQL, and the counts it produces.
/// </summary>
public sealed class CampaignStatusGroupingTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Mar = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Jun = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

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
    public async Task Grouping_by_status_runs_in_sql_and_counts_each_status()
    {
        await SeedAsync();

        await using var context = CreateContext();

        var grouped = context.Campaigns
            .GroupBy(c => c.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() });

        // ToQueryString is the assertion that matters: it renders the SQL the provider will actually run, so a
        // grouping that had degraded to client evaluation could not produce a GROUP BY here.
        var sql = grouped.ToQueryString();
        Assert.Contains("GROUP BY", sql, StringComparison.OrdinalIgnoreCase);

        var counts = await grouped.ToDictionaryAsync(x => x.Status, x => x.Count);

        Assert.Equal(2, counts[CampaignStatus.Draft]);
        Assert.Equal(1, counts[CampaignStatus.Active]);
        Assert.Equal(1, counts[CampaignStatus.Archived]);

        // Only the statuses present come back — seeding the empty ones is the handler's job, not the query's.
        Assert.False(counts.ContainsKey(CampaignStatus.Planned));
        Assert.False(counts.ContainsKey(CampaignStatus.Completed));
    }

    [Fact]
    public async Task Grouping_excludes_deleted_rows()
    {
        var typeId = await SeedAsync();

        await using (var context = CreateContext())
        {
            var doomed = CampaignAggregate.Create(
                "Doomed", Now, typeId, CampaignPeriod.Create(Mar, Jun), CampaignStatus.Active);
            context.Campaigns.Add(doomed);
            await context.SaveChangesAsync();

            context.Campaigns.Remove(doomed);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var counts = await context.Campaigns
                .GroupBy(c => c.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Status, x => x.Count);

            // A deleted campaign is not a statistic. Campaign is audited rather than soft-deletable, so `Remove`
            // takes the row out and the grouping never sees it — no filter is involved, and none is added here.
            Assert.Equal(1, counts[CampaignStatus.Active]);
        }
    }

    /// <summary>Two Draft, one Active, one Archived — and no Planned or Completed, so the seeding of empty
    /// buckets is observable as the query's omission rather than as a coincidence.</summary>
    private async Task<Guid> SeedAsync()
    {
        await using var context = CreateContext();

        var type = CampaignType.Create("Fundraising", TestCatalogueCode.Next());
        context.CampaignTypes.Add(type);
        await context.SaveChangesAsync();

        var archived = CampaignAggregate.Create("Gone", Now, type.Id, CampaignPeriod.Create(Mar, Jun));
        archived.Archive(Now);

        context.Campaigns.AddRange(
            CampaignAggregate.Create("Draft One", Now, type.Id, CampaignPeriod.Create(Mar, Jun)),
            CampaignAggregate.Create("Draft Two", Now, type.Id, CampaignPeriod.Create(Mar, Jun)),
            CampaignAggregate.Create("Live", Now, type.Id, CampaignPeriod.Create(Mar, Jun), CampaignStatus.Active),
            archived);

        await context.SaveChangesAsync();
        return type.Id;
    }
}
