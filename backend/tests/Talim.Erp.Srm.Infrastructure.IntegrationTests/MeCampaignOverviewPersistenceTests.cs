using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Campaigns.Enums;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using CampaignAggregate = Talim.Erp.Srm.Domain.Campaigns.Aggregates.Campaign;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The repository's per-manager dashboard read against real Postgres: it counts only the caller's own campaigns,
/// treats Completed/Archived as terminal (excluded from Active and from the delayed rule), and surfaces the next
/// campaign reaching its end date within the window — mirroring
/// <c>MineProjectOverviewPersistenceTests</c>'s coverage for Project.
/// </summary>
public sealed class MeCampaignOverviewPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 8, 14, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid Me = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Other = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _fundraising;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var fundraising = CampaignType.Create("Fundraising", TestCatalogueCode.Next());
        context.CampaignTypes.Add(fundraising);
        await context.SaveChangesAsync();

        _fundraising = fundraising.Id;
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    [Fact]
    public async Task Counts_only_my_campaigns_and_surfaces_the_next_ending()
    {
        var dueSoonEnd = Now.AddDays(4);
        var delayedEnd = Now.AddDays(-1);
        var completedEnd = Now.AddDays(3);
        var otherEnd = Now.AddDays(2);

        await using (var context = CreateContext())
        {
            // mine, Active, ends in 4 days -> Total + Active + DueSoon
            var dueSoon = CampaignAggregate.Create(
                "Autumn Appeal", Now, _fundraising, CampaignPeriod.Create(Now.AddDays(-10), dueSoonEnd), CampaignStatus.Active);
            dueSoon.SetManager(Me, Now);

            // mine, Active, ended yesterday -> Total + Active + Delayed (not DueSoon)
            var delayed = CampaignAggregate.Create(
                "Overdue Drive", Now, _fundraising, CampaignPeriod.Create(Now.AddDays(-20), delayedEnd), CampaignStatus.Active);
            delayed.SetManager(Me, Now);

            // mine, Completed (terminal), ends in 3 days -> Total only (not Active, not DueSoon)
            var completed = CampaignAggregate.Create(
                "Wrapped Up", Now, _fundraising, CampaignPeriod.Create(Now.AddDays(-30), completedEnd), CampaignStatus.Active);
            completed.SetManager(Me, Now);
            completed.Complete(Now);

            // other manager, Active, ends in 2 days -> excluded
            var others = CampaignAggregate.Create(
                "Not Mine", Now, _fundraising, CampaignPeriod.Create(Now.AddDays(-5), otherEnd), CampaignStatus.Active);
            others.SetManager(Other, Now);

            context.Campaigns.AddRange(dueSoon, delayed, completed, others);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var sut = new CampaignRepository(context);

            var result = await sut.GetMineOverviewAsync(Me, Now, Now.AddDays(7), 5, CancellationToken.None);

            Assert.Equal(3, result.Total);
            Assert.Equal(2, result.Active);
            Assert.Equal(1, result.Delayed);
            Assert.Equal(1, result.DueSoonCount);

            var row = Assert.Single(result.DueSoon);
            Assert.Equal("Autumn Appeal", row.Name);
            Assert.Equal(dueSoonEnd, row.EndDate);
            Assert.Equal(CampaignStatus.Active.Name, row.Status);
        }
    }
}
