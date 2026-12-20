using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The project statistics against real Postgres: the scalars, the two column sums, the four partitions, and the
/// delay count — the first metric in this capability that depends on the clock, and the first that shares a
/// predicate with a per-row read.
/// </summary>
public sealed class ProjectStatisticsPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Created = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>The instant every delay assertion is made at. Fixed, so the counts do not depend on when the
    /// suite runs — the whole point of the repository taking the instant as a parameter.</summary>
    private static readonly DateTimeOffset Now = new(2026, 7, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _relief;
    private Guid _wash;
    private Guid _kenya;
    private Guid _sudan;
    private Guid _campaign;
    private Guid _partner;
    private Guid _currency;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var relief = ProjectType.Create("Relief");
        var wash = ProjectType.Create("WASH");
        var kenya = Country.Create("Freedonia", TestCatalogueCode.Next());
        var kenyaCity = City.Create(kenya.Id, $"City-{Guid.NewGuid():N}");
        var sudan = Country.Create("Zamunda", TestCatalogueCode.Next());
        var sudanCity = City.Create(sudan.Id, $"City-{Guid.NewGuid():N}");
        // Currency takes the code first, unlike Country — the one catalogue in this seed with that order.
        var currency = Currency.Create(TestCatalogueCode.Next(), "US Dollar");
        var campaignType = CampaignType.Create("Fundraising", TestCatalogueCode.Next());
        var partnerType = PartnerType.Create("NGO");

        context.ProjectTypes.AddRange(relief, wash);
        context.Countries.AddRange(kenya, sudan);
        context.Cities.AddRange(kenyaCity, sudanCity);
        context.Currencies.Add(currency);
        context.CampaignTypes.Add(campaignType);
        context.PartnerTypes.Add(partnerType);
        await context.SaveChangesAsync();

        var campaign = Campaign.Create(
            "Winter Appeal", Created, campaignType.Id,
            CampaignPeriod.Create(Created, Created.AddMonths(6)));
        var partner = PartnerTestData.ValidPartner(kenya.Id, kenyaCity.Id, partnerType.Id, "Acme Relief");
        context.Campaigns.Add(campaign);
        context.Partners.Add(partner);
        await context.SaveChangesAsync();

        _relief = relief.Id;
        _wash = wash.Id;
        _kenya = kenya.Id;
        _sudan = sudan.Id;
        _currency = currency.Id;
        _campaign = campaign.Id;
        _partner = partner.Id;
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    [Fact]
    public async Task An_empty_module_reports_zeros_rather_than_failing()
    {
        await using var context = CreateContext();
        var counts = await new ProjectRepository(context).GetStatisticsAsync(Now, CancellationToken.None);

        Assert.Equal(0, counts.Total);
        Assert.Equal(0, counts.Paused);
        Assert.Equal(0, counts.Delayed);
        Assert.Equal(0, counts.Beneficiaries);
        Assert.Equal(0, counts.TargetQuantity);
        Assert.Empty(counts.ByStatus);
        Assert.Empty(counts.ByType);
    }

    [Fact]
    public async Task Partitions_sum_to_the_total()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new ProjectRepository(context).GetStatisticsAsync(Now, CancellationToken.None);

        Assert.Equal(5, counts.Total);
        Assert.Equal(counts.Total, counts.ByStatus.Values.Sum());
        Assert.Equal(counts.Total, counts.ByPriority.Values.Sum());
        Assert.Equal(counts.Total, counts.ByType.Values.Sum());
        Assert.Equal(counts.Total, counts.ByCountry.Values.Sum());

        Assert.Equal(3, counts.ByType[_relief]);
        Assert.Equal(2, counts.ByType[_wash]);
        Assert.Equal(4, counts.ByCountry[_kenya]);
        Assert.Equal(1, counts.ByCountry[_sudan]);
    }

    [Fact]
    public async Task The_sums_add_the_column_and_treat_a_missing_value_as_zero()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new ProjectRepository(context).GetStatisticsAsync(Now, CancellationToken.None);

        // 1200 + 800 + 0 + 0 + 500: the two projects recording nothing contribute zero rather than dropping out,
        // so `total` stays the denominator for an average.
        Assert.Equal(2500, counts.Beneficiaries);
        Assert.Equal(150, counts.TargetQuantity);
        Assert.Equal(5, counts.Total);
    }

    [Fact]
    public async Task Delay_counts_only_the_overdue_live_unpaused_projects()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new ProjectRepository(context).GetStatisticsAsync(Now, CancellationToken.None);

        // Of the five: "Late" is overdue and live; "Completed Late" is terminal; "Paused Late" is paused;
        // "Ongoing" has no end date; "Future" ends after the instant.
        Assert.Equal(1, counts.Delayed);
    }

    [Fact]
    public async Task The_aggregate_count_agrees_with_the_per_row_rule()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new ProjectRepository(context).GetStatisticsAsync(Now, CancellationToken.None);

        // The anti-drift test: the list projects IsDelayed per row, the statistics count in SQL. Both come from
        // Project's one delay rule, and this is what fails if a second definition ever appears.
        var perRow = (await context.Projects.ToListAsync()).Count(p => p.IsDelayed(Now));

        Assert.Equal(perRow, counts.Delayed);
    }

    [Fact]
    public async Task Pause_is_independent_of_status()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new ProjectRepository(context).GetStatisticsAsync(Now, CancellationToken.None);

        // The paused project is InProgress and stays in that bucket — a pause is a separate axis, not a status.
        Assert.Equal(1, counts.Paused);
        Assert.Equal(3, counts.ByStatus[ProjectStatus.InProgress]);
        Assert.Equal(counts.Total, counts.ByStatus.Values.Sum());
    }

    [Fact]
    public async Task A_deleted_project_counts_nowhere()
    {
        await SeedAsync();

        await using (var context = CreateContext())
        {
            var doomed = await context.Projects.SingleAsync(p => p.Title == "Future");
            context.Projects.Remove(doomed);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var counts = await new ProjectRepository(context).GetStatisticsAsync(Now, CancellationToken.None);

            // Project is audited rather than soft-deletable, so the row is gone and no filter is involved.
            Assert.Equal(4, counts.Total);
            Assert.Equal(counts.Total, counts.ByStatus.Values.Sum());
        }
    }

    /// <summary>
    /// Five projects covering every delay branch and both sum cases, at the fixed instant 2026-07-01:
    /// <list type="bullet">
    /// <item><description><b>Late</b> — ended 2026-06-01, InProgress, not paused → delayed. 1200 beneficiaries.</description></item>
    /// <item><description><b>Completed Late</b> — ended 2026-06-01, Completed → not delayed. 800 beneficiaries.</description></item>
    /// <item><description><b>Paused Late</b> — ended 2026-06-01, InProgress, paused → not delayed.</description></item>
    /// <item><description><b>Ongoing</b> — no end date, InProgress → never delayed.</description></item>
    /// <item><description><b>Future</b> — ends 2026-12-01, Draft → not delayed. 500 beneficiaries, 150 target.</description></item>
    /// </list>
    /// </summary>
    private async Task SeedAsync()
    {
        await using var context = CreateContext();

        var ended = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
        var future = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

        var late = NewProject("Late", "2026-RAM-KEN-01", _relief, _kenya, ProjectPeriod.Create(Created, ended), 1200);
        Start(late);

        var completedLate = NewProject(
            "Completed Late", "2026-RAM-KEN-02", _relief, _kenya, ProjectPeriod.Create(Created, ended), 800);
        Start(completedLate);
        completedLate.Complete(Created);

        var pausedLate = NewProject(
            "Paused Late", "2026-RAM-KEN-03", _wash, _kenya, ProjectPeriod.Create(Created, ended));
        Start(pausedLate);
        pausedLate.Pause("supplier dispute", null, Created);

        var ongoing = NewProject(
            "Ongoing", "2026-RAM-SDN-01", _wash, _sudan, ProjectPeriod.Create(Created, null));
        Start(ongoing);

        var futureProject = NewProject(
            "Future", "2026-RAM-KEN-04", _relief, _kenya, ProjectPeriod.Create(Created, future), 500, 150);

        context.Projects.AddRange(late, completedLate, pausedLate, ongoing, futureProject);
        await context.SaveChangesAsync();
    }

    private ProjectAggregate NewProject(
        string title,
        string code,
        Guid typeId,
        Guid countryId,
        ProjectPeriod period,
        int? beneficiaries = null,
        int? targetQty = null) =>
        ProjectAggregate.Create(
            title, code, 2026, 1, Created, typeId, _campaign, _partner, countryId, period,
            ProjectPriority.High, _currency, 1.5m, targetQty: targetQty, beneficiaryCount: beneficiaries);

    /// <summary>Draft → Proposal → Planned → InProgress, the only route to a live project.</summary>
    private static void Start(ProjectAggregate project)
    {
        project.Submit(Created);
        project.Approve(Guid.NewGuid(), Created);
        project.Start(Created);
    }
}
