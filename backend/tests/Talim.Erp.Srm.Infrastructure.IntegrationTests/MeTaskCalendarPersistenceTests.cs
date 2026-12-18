using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The current user's calendar tasks against real Postgres: only tasks assigned to the caller, due inside the
/// half-open window <c>[from, to)</c>, never Completed/Cancelled, flagged overdue by <c>TaskItem.IsOverdue</c>.
/// </summary>
public sealed class MeTaskCalendarPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Created = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset From = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset To = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid Me = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Other = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _taskType;
    private Guid _partner;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var taskType = TaskType.Create("Call");
        var country = Country.Create("Freedonia", TestCatalogueCode.Next());
        var city = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var partnerType = PartnerType.Create("NGO");

        context.TaskTypes.Add(taskType);
        context.Countries.Add(country);
        context.Cities.Add(city);
        context.PartnerTypes.Add(partnerType);
        await context.SaveChangesAsync();

        var partner = PartnerTestData.ValidPartner(country.Id, city.Id, partnerType.Id, "Acme Relief");
        context.Partners.Add(partner);
        await context.SaveChangesAsync();

        _taskType = taskType.Id;
        _partner = partner.Id;
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    private async Task<IReadOnlyList<MeCalendarRow>> Read()
    {
        await using var context = CreateContext();
        return await new TaskRepository(context).GetMineCalendarAsync(Me, From, To, Now, CancellationToken.None);
    }

    [Fact]
    public async Task Only_my_tasks_are_returned()
    {
        await using (var context = CreateContext())
        {
            context.Tasks.AddRange(NewTask(Me, Now.AddDays(1), "Mine"), NewTask(Other, Now.AddDays(1), "Theirs"));
            await context.SaveChangesAsync();
        }

        var row = Assert.Single(await Read());
        Assert.Equal("Mine", row.Title);
    }

    [Fact]
    public async Task From_is_inclusive_and_to_is_exclusive()
    {
        await using (var context = CreateContext())
        {
            context.Tasks.AddRange(
                NewTask(Me, From.AddTicks(-10), "Before"),
                NewTask(Me, From, "AtFrom"),
                NewTask(Me, To.AddTicks(-10), "JustBeforeTo"),
                NewTask(Me, To, "AtTo"));
            await context.SaveChangesAsync();
        }

        var titles = (await Read()).Select(r => r.Title).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(["AtFrom", "JustBeforeTo"], titles);
    }

    [Fact]
    public async Task Completed_and_cancelled_tasks_are_excluded_open_ones_included()
    {
        await using (var context = CreateContext())
        {
            var pending = NewTask(Me, Now.AddDays(1), "Pending");

            var inProgress = NewTask(Me, Now.AddDays(1), "InProgress");
            inProgress.Start(Created);

            var completed = NewTask(Me, Now.AddDays(1), "Completed");
            completed.Start(Created);
            completed.Complete(Created);

            var cancelled = NewTask(Me, Now.AddDays(1), "Cancelled");
            cancelled.Cancel(null, null, Created);

            context.Tasks.AddRange(pending, inProgress, completed, cancelled);
            await context.SaveChangesAsync();
        }

        var titles = (await Read()).Select(r => r.Title).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(["InProgress", "Pending"], titles);
    }

    [Fact]
    public async Task Overdue_follows_the_task_rule_and_the_row_carries_the_task_fields()
    {
        Guid lateId;
        await using (var context = CreateContext())
        {
            var lateTask = NewTask(Me, Now.AddDays(-2), "Late", TaskItemPriority.High);
            lateTask.Block("waiting on the partner", null, Created);
            var upcomingTask = NewTask(Me, Now.AddDays(2), "Upcoming");
            context.Tasks.AddRange(lateTask, upcomingTask);
            await context.SaveChangesAsync();
            lateId = lateTask.Id;
        }

        var rows = await Read();

        var late = Assert.Single(rows, r => r.Title == "Late");
        Assert.Equal(MeCalendarItemKind.Task, late.Kind);
        Assert.Equal(lateId, late.Id);
        Assert.Equal(Now.AddDays(-2), late.Date);
        Assert.Equal(MeCalendarDateKind.Due, late.DateKind);
        Assert.Equal(TaskItemStatus.Pending.Name, late.Status);
        Assert.True(late.IsOverdue);
        Assert.Equal(TaskItemPriority.High.Name, late.Priority);
        Assert.True(late.IsBlocked);
        Assert.Null(late.IsPaused);

        var upcoming = Assert.Single(rows, r => r.Title == "Upcoming");
        Assert.False(upcoming.IsOverdue);
        Assert.False(upcoming.IsBlocked);
    }

    // Attach to a partner so RequireExactlyOneOwner holds.
    private TaskItem NewTask(Guid assignee, DateTimeOffset dueAt, string title, TaskItemPriority? priority = null) =>
        TaskItem.Create(
            title, dueAt, Created, _taskType, assignee, priority ?? TaskItemPriority.Medium, partnerId: _partner);
}
