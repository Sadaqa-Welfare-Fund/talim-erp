using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Campaigns.Enums;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using CampaignAggregate = Talim.Erp.Srm.Domain.Campaigns.Aggregates.Campaign;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The current user's calendar campaigns against real Postgres: only campaigns the caller manages, with an end
/// date inside the half-open window <c>[from, to)</c>, never Completed/Archived, flagged overdue by
/// <c>Campaign.IsDelayed</c>.
/// </summary>
public sealed class MeCampaignCalendarPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Created = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset From = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset To = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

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

    private async Task<IReadOnlyList<MeCalendarRow>> Read()
    {
        await using var context = CreateContext();
        return await new CampaignRepository(context).GetMineCalendarAsync(Me, From, To, Now, CancellationToken.None);
    }

    private async Task Seed(params CampaignAggregate[] campaigns)
    {
        await using var context = CreateContext();
        context.Campaigns.AddRange(campaigns);
        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task Only_my_campaigns_are_returned()
    {
        await Seed(NewCampaign("Mine", Me, Now.AddDays(1)), NewCampaign("Theirs", Other, Now.AddDays(1)));

        var row = Assert.Single(await Read());
        Assert.Equal("Mine", row.Title);
    }

    [Fact]
    public async Task From_is_inclusive_and_to_is_exclusive()
    {
        await Seed(
            NewCampaign("Before", Me, From.AddTicks(-10)),
            NewCampaign("AtFrom", Me, From),
            NewCampaign("JustBeforeTo", Me, To.AddTicks(-10)),
            NewCampaign("AtTo", Me, To));

        var titles = (await Read()).Select(r => r.Title).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(["AtFrom", "JustBeforeTo"], titles);
    }

    [Fact]
    public async Task Terminal_statuses_are_excluded_and_draft_is_included()
    {
        var draft = NewCampaign("Draft", Me, Now.AddDays(1));
        var active = NewCampaign("Active", Me, Now.AddDays(1), CampaignStatus.Active);

        var completed = NewCampaign("Completed", Me, Now.AddDays(1), CampaignStatus.Active);
        completed.Complete(Created);

        var archived = NewCampaign("Archived", Me, Now.AddDays(1));
        archived.Archive(Created);

        await Seed(draft, active, completed, archived);

        var titles = (await Read()).Select(r => r.Title).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(["Active", "Draft"], titles);
    }

    [Fact]
    public async Task Overdue_follows_the_delayed_rule_and_the_row_carries_the_campaign_fields()
    {
        var late = NewCampaign("Late", Me, Now.AddDays(-2), CampaignStatus.Active);
        var upcoming = NewCampaign("Upcoming", Me, Now.AddDays(2), CampaignStatus.Active);
        await Seed(late, upcoming);

        var rows = await Read();

        var lateRow = Assert.Single(rows, r => r.Title == "Late");
        Assert.Equal(MeCalendarItemKind.Campaign, lateRow.Kind);
        Assert.Equal(late.Id, lateRow.Id);
        Assert.Equal(Now.AddDays(-2), lateRow.Date);
        Assert.Equal(MeCalendarDateKind.End, lateRow.DateKind);
        Assert.Equal(CampaignStatus.Active.Name, lateRow.Status);
        Assert.True(lateRow.IsOverdue);
        Assert.Null(lateRow.Priority);
        Assert.Null(lateRow.IsBlocked);
        Assert.Null(lateRow.IsPaused);

        Assert.False(Assert.Single(rows, r => r.Title == "Upcoming").IsOverdue);
    }

    private CampaignAggregate NewCampaign(
        string name, Guid managerUserId, DateTimeOffset endDate, CampaignStatus? status = null)
    {
        var campaign = CampaignAggregate.Create(
            name, Created, _fundraising, CampaignPeriod.Create(Created, endDate), status);
        campaign.SetManager(managerUserId, Created);
        return campaign;
    }
}
