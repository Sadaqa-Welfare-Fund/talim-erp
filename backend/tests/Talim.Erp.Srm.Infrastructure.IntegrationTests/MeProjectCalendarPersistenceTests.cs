using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The current user's calendar projects against real Postgres: only projects the caller manages, with an end
/// date inside the half-open window <c>[from, to)</c>, never Completed/Rejected/Cancelled, flagged overdue by
/// <c>Project.IsDelayed</c> — so a paused project past its end is not.
/// </summary>
public sealed class MeProjectCalendarPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Created = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset From = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset To = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid Me = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Other = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _projectType;
    private Guid _country;
    private Guid _campaign;
    private Guid _partner;
    private Guid _currency;
    private int _sequence;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var projectType = ProjectType.Create("Relief");
        var country = Country.Create("Freedonia", TestCatalogueCode.Next());
        var city = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var currency = Currency.Create(TestCatalogueCode.Next(), "US Dollar");
        var campaignType = CampaignType.Create("Fundraising", TestCatalogueCode.Next());
        var partnerType = PartnerType.Create("NGO");

        context.ProjectTypes.Add(projectType);
        context.Countries.Add(country);
        context.Cities.Add(city);
        context.Currencies.Add(currency);
        context.CampaignTypes.Add(campaignType);
        context.PartnerTypes.Add(partnerType);
        await context.SaveChangesAsync();

        var campaign = Campaign.Create(
            "Winter Appeal", Created, campaignType.Id, CampaignPeriod.Create(Created, Created.AddMonths(6)));
        var partner = PartnerTestData.ValidPartner(country.Id, city.Id, partnerType.Id, "Acme Relief");
        context.Campaigns.Add(campaign);
        context.Partners.Add(partner);
        await context.SaveChangesAsync();

        _projectType = projectType.Id;
        _country = country.Id;
        _currency = currency.Id;
        _campaign = campaign.Id;
        _partner = partner.Id;
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    private async Task<IReadOnlyList<MeCalendarRow>> Read()
    {
        await using var context = CreateContext();
        return await new ProjectRepository(context).GetMineCalendarAsync(Me, From, To, Now, CancellationToken.None);
    }

    private async Task Seed(params ProjectAggregate[] projects)
    {
        await using var context = CreateContext();
        context.Projects.AddRange(projects);
        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task Only_my_projects_are_returned()
    {
        await Seed(NewProject("Mine", Me, Now.AddDays(1)), NewProject("Theirs", Other, Now.AddDays(1)));

        var row = Assert.Single(await Read());
        Assert.Equal("Mine", row.Title);
    }

    [Fact]
    public async Task From_is_inclusive_and_to_is_exclusive()
    {
        await Seed(
            NewProject("Before", Me, From.AddTicks(-10)),
            NewProject("AtFrom", Me, From),
            NewProject("JustBeforeTo", Me, To.AddTicks(-10)),
            NewProject("AtTo", Me, To));

        var titles = (await Read()).Select(r => r.Title).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(["AtFrom", "JustBeforeTo"], titles);
    }

    [Fact]
    public async Task An_ongoing_project_is_excluded()
    {
        await Seed(
            NewProject("Ongoing", Me, null),
            NewProject("Ending", Me, Now.AddDays(1)));

        var row = Assert.Single(await Read());
        Assert.Equal("Ending", row.Title);
    }

    [Fact]
    public async Task Terminal_statuses_are_excluded_and_draft_is_included()
    {
        var draft = NewProject("Draft", Me, Now.AddDays(1));

        var inProgress = NewProject("InProgress", Me, Now.AddDays(1));
        Start(inProgress);

        var completed = NewProject("Completed", Me, Now.AddDays(1));
        Start(completed);
        completed.Complete(Created);

        var rejected = NewProject("Rejected", Me, Now.AddDays(1));
        rejected.Submit(Created);
        rejected.Reject(null, "Out of scope", Created);

        var cancelled = NewProject("Cancelled", Me, Now.AddDays(1));
        cancelled.Cancel(null, null, Created);

        await Seed(draft, inProgress, completed, rejected, cancelled);

        var titles = (await Read()).Select(r => r.Title).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(["Draft", "InProgress"], titles);
    }

    [Fact]
    public async Task Overdue_follows_the_delayed_rule_and_a_paused_past_end_project_is_not_overdue()
    {
        var late = NewProject("Late", Me, Now.AddDays(-2));
        Start(late);

        var pausedLate = NewProject("PausedLate", Me, Now.AddDays(-2));
        Start(pausedLate);
        pausedLate.Pause("Waiting on funds", null, Created);

        var draftLate = NewProject("DraftLate", Me, Now.AddDays(-3));

        var upcoming = NewProject("Upcoming", Me, Now.AddDays(2));
        Start(upcoming);

        await Seed(late, pausedLate, draftLate, upcoming);

        var rows = await Read();

        var lateRow = Assert.Single(rows, r => r.Title == "Late");
        Assert.Equal(MeCalendarItemKind.Project, lateRow.Kind);
        Assert.Equal(late.Id, lateRow.Id);
        Assert.Equal(Now.AddDays(-2), lateRow.Date);
        Assert.Equal(MeCalendarDateKind.End, lateRow.DateKind);
        Assert.Equal(ProjectStatus.InProgress.Name, lateRow.Status);
        Assert.True(lateRow.IsOverdue);
        Assert.Null(lateRow.Priority);
        Assert.Null(lateRow.IsBlocked);
        Assert.False(lateRow.IsPaused);

        var pausedRow = Assert.Single(rows, r => r.Title == "PausedLate");
        Assert.False(pausedRow.IsOverdue);
        Assert.True(pausedRow.IsPaused);

        // Pre-active is shown and can be flagged, matching the KPIs' terminal set.
        Assert.True(Assert.Single(rows, r => r.Title == "DraftLate").IsOverdue);
        Assert.False(Assert.Single(rows, r => r.Title == "Upcoming").IsOverdue);
    }

    private ProjectAggregate NewProject(string title, Guid managerUserId, DateTimeOffset? endDate) =>
        ProjectAggregate.Create(
            title, $"2026-RAM-KEN-{++_sequence:00}", 2026, _sequence, Created, _projectType, _campaign, _partner,
            _country, ProjectPeriod.Create(Created, endDate), ProjectPriority.High, _currency, 1.5m,
            managerUserId: managerUserId);

    /// <summary>Draft → Proposal → Planned → InProgress, the only route to a live project.</summary>
    private static void Start(ProjectAggregate project)
    {
        project.Submit(Created);
        project.Approve(Guid.NewGuid(), Created);
        project.Start(Created);
    }
}
