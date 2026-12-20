using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Domain.Tasks.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The task statistics against real Postgres: the scalars, the four partitions — including the derived owner-kind
/// one, which has no column behind it — and the tag tally. Also the three-way agreement on the overdue rule, now
/// that the aggregate, the list specification and this count all read it from one place.
/// </summary>
public sealed class TaskStatisticsPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Created = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>The instant every overdue assertion is made at. Fixed, so the counts do not depend on when the
    /// suite runs.</summary>
    private static readonly DateTimeOffset Now = new(2026, 7, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _call;
    private Guid _visit;
    private Guid _urgentTag;
    private Guid _fieldTag;
    private Guid _partner;
    private Guid _campaign;
    private Guid _assignee;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var call = TaskType.Create("Call");
        var visit = TaskType.Create("Visit");
        var urgent = Tag.Create("Urgent");
        var field = Tag.Create("Field");
        var country = Country.Create("Freedonia", TestCatalogueCode.Next());
        var countryCity = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var partnerType = PartnerType.Create("NGO");
        var campaignType = CampaignType.Create("Fundraising", TestCatalogueCode.Next());

        context.TaskTypes.AddRange(call, visit);
        context.Tags.AddRange(urgent, field);
        context.Countries.Add(country);
        context.Cities.Add(countryCity);
        context.PartnerTypes.Add(partnerType);
        context.CampaignTypes.Add(campaignType);
        await context.SaveChangesAsync();

        var partner = PartnerTestData.ValidPartner(country.Id, countryCity.Id, partnerType.Id, "Acme Relief");
        var campaign = Campaign.Create(
            "Winter Appeal", Created, campaignType.Id, CampaignPeriod.Create(Created, Created.AddMonths(6)));
        context.Partners.Add(partner);
        context.Campaigns.Add(campaign);
        await context.SaveChangesAsync();

        _call = call.Id;
        _visit = visit.Id;
        _urgentTag = urgent.Id;
        _fieldTag = field.Id;
        _partner = partner.Id;
        _campaign = campaign.Id;
        _assignee = Guid.NewGuid();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    [Fact]
    public async Task An_empty_module_reports_zeros_rather_than_failing()
    {
        await using var context = CreateContext();
        var counts = await new TaskRepository(context).GetStatisticsAsync(Now, CancellationToken.None);

        Assert.Equal(0, counts.Total);
        Assert.Equal(0, counts.Blocked);
        Assert.Equal(0, counts.Overdue);
        Assert.Empty(counts.ByStatus);
        Assert.Empty(counts.ByOwnerKind);
        Assert.Empty(counts.WithTag);
    }

    [Fact]
    public async Task Partitions_sum_to_the_total_and_the_tally_does_not()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new TaskRepository(context).GetStatisticsAsync(Now, CancellationToken.None);

        Assert.Equal(5, counts.Total);
        Assert.Equal(counts.Total, counts.ByStatus.Values.Sum());
        Assert.Equal(counts.Total, counts.ByPriority.Values.Sum());
        Assert.Equal(counts.Total, counts.ByType.Values.Sum());
        // The derived axis sums because the aggregate guarantees exactly one owner, not because the data happens
        // to cooperate.
        Assert.Equal(counts.Total, counts.ByOwnerKind.Values.Sum());

        // Three tag links across two tasks, three tasks with none.
        Assert.Equal(3, counts.WithTag.Values.Sum());
        Assert.NotEqual(counts.Total, counts.WithTag.Values.Sum());
    }

    [Fact]
    public async Task Owner_kind_groups_in_sql_rather_than_in_memory()
    {
        await SeedAsync();

        await using var context = CreateContext();

        // The axis has no column behind it, so the grouping is a CASE the provider has to translate. A fallback
        // to client evaluation would read the whole table to produce four numbers, and would look identical from
        // the outside — hence asserting the SQL rather than only the counts.
        var partner = TaskOwnerKind.Partner.Name;
        var campaign = TaskOwnerKind.Campaign.Name;
        var project = TaskOwnerKind.Project.Name;
        var contact = TaskOwnerKind.Contact.Name;

        var grouped = context.Tasks
            .GroupBy(t =>
                t.PartnerId != null ? partner
                : t.CampaignId != null ? campaign
                : t.ProjectId != null ? project
                : contact)
            .Select(g => new { Kind = g.Key, Count = g.Count() });

        var sql = grouped.ToQueryString();
        Assert.Contains("GROUP BY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CASE", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Owner_kind_buckets_the_kind_not_the_owner()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new TaskRepository(context).GetStatisticsAsync(Now, CancellationToken.None);

        // Four tasks hang off the partner, one off the campaign — and no bucket exists for *which* partner.
        Assert.Equal(4, counts.ByOwnerKind[TaskOwnerKind.Partner]);
        Assert.Equal(1, counts.ByOwnerKind[TaskOwnerKind.Campaign]);
        Assert.False(counts.ByOwnerKind.ContainsKey(TaskOwnerKind.Project));
        Assert.False(counts.ByOwnerKind.ContainsKey(TaskOwnerKind.Contact));
    }

    [Fact]
    public async Task A_blocked_past_due_task_is_counted_in_both_scalars()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new TaskRepository(context).GetStatisticsAsync(Now, CancellationToken.None);

        // The deliberate divergence from the project delay rule: a block is an impediment nobody chose, so a
        // blocked late task stays late. The two scalars overlap and both are correct.
        Assert.Equal(1, counts.Blocked);
        Assert.Equal(3, counts.Overdue);
    }

    [Fact]
    public async Task Finished_tasks_are_never_overdue()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new TaskRepository(context).GetStatisticsAsync(Now, CancellationToken.None);

        // Of the four past-due tasks, one is Completed and therefore out; the future one is out on its date.
        Assert.Equal(1, counts.ByStatus[TaskItemStatus.Completed]);
        Assert.Equal(3, counts.Overdue);
    }

    [Fact]
    public async Task Every_reader_of_the_overdue_rule_agrees()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var repository = new TaskRepository(context);
        var counts = await repository.GetStatisticsAsync(Now, CancellationToken.None);

        // Three readers, one rule: the aggregate count, the list specification's filter, and the per-row method.
        // Before this change the last two were separate definitions kept in step by a test; now this asserts a
        // property that holds by construction, and fails if anyone reintroduces a copy.
        var tasks = await context.Tasks.ToListAsync();
        var perRow = tasks.Count(t => t.IsOverdue(Now));
        var throughSpecification = await context.Tasks
            .CountAsync(TasksListSpecification.OverduePredicate(Now));

        Assert.Equal(perRow, counts.Overdue);
        Assert.Equal(throughSpecification, counts.Overdue);
    }

    [Fact]
    public async Task A_deleted_task_counts_nowhere()
    {
        await SeedAsync();

        await using (var context = CreateContext())
        {
            var doomed = await context.Tasks.SingleAsync(t => t.Title == "Future");
            context.Tasks.Remove(doomed);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var counts = await new TaskRepository(context).GetStatisticsAsync(Now, CancellationToken.None);

            // TaskItem is audited rather than soft-deletable, so the row is gone and no filter is involved.
            Assert.Equal(4, counts.Total);
            Assert.Equal(counts.Total, counts.ByOwnerKind.Values.Sum());
        }
    }

    /// <summary>
    /// Five tasks at the fixed instant 2026-07-01, covering every branch under test:
    /// <list type="bullet">
    /// <item><description><b>Late Pending</b> — due 2026-06-01, Pending, partner-owned, two tags → overdue.</description></item>
    /// <item><description><b>Late Blocked</b> — due 2026-06-01, Pending, blocked, partner-owned, one tag →
    /// overdue <em>and</em> blocked.</description></item>
    /// <item><description><b>Late InProgress</b> — due 2026-06-01, InProgress, campaign-owned → overdue.</description></item>
    /// <item><description><b>Late Completed</b> — due 2026-06-01, Completed, partner-owned → not overdue.</description></item>
    /// <item><description><b>Future</b> — due 2026-12-01, Pending, partner-owned → not overdue.</description></item>
    /// </list>
    /// </summary>
    private async Task SeedAsync()
    {
        await using var context = CreateContext();

        var past = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
        var future = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

        var latePending = NewTask("Late Pending", past, _call, partnerId: _partner);
        latePending.SetTags([_urgentTag, _fieldTag]);

        var lateBlocked = NewTask("Late Blocked", past, _call, partnerId: _partner);
        lateBlocked.SetTags([_urgentTag]);
        lateBlocked.Block("waiting on the partner", null, Created);

        var lateInProgress = NewTask("Late InProgress", past, _visit, campaignId: _campaign);
        lateInProgress.Start(Created);

        var lateCompleted = NewTask("Late Completed", past, _call, partnerId: _partner);
        lateCompleted.Start(Created);
        lateCompleted.Complete(Created);

        var futureTask = NewTask("Future", future, _visit, partnerId: _partner);

        context.Tasks.AddRange(latePending, lateBlocked, lateInProgress, lateCompleted, futureTask);
        await context.SaveChangesAsync();
    }

    private TaskItem NewTask(
        string title, DateTimeOffset dueAt, Guid typeId, Guid? partnerId = null, Guid? campaignId = null) =>
        TaskItem.Create(
            title, dueAt, Created, typeId, _assignee, TaskItemPriority.Medium,
            partnerId: partnerId, campaignId: campaignId);
}
