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
/// The current user's task dashboard against real Postgres: scoping to one assignee, the open/overdue/blocked
/// scalars, and the due-soon window and its truncated, ordered list.
/// </summary>
public sealed class MeTaskOverviewPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Created = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>The instant every assertion is made at. Fixed, so the counts do not depend on when the suite
    /// runs.</summary>
    private static readonly DateTimeOffset Now = new(2026, 8, 14, 0, 0, 0, TimeSpan.Zero);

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
        var countryCity = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var partnerType = PartnerType.Create("NGO");

        context.TaskTypes.Add(taskType);
        context.Countries.Add(country);
        context.Cities.Add(countryCity);
        context.PartnerTypes.Add(partnerType);
        await context.SaveChangesAsync();

        var partner = PartnerTestData.ValidPartner(country.Id, countryCity.Id, partnerType.Id, "Acme Relief");
        context.Partners.Add(partner);
        await context.SaveChangesAsync();

        _taskType = taskType.Id;
        _partner = partner.Id;
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    [Fact]
    public async Task Counts_only_my_tasks_and_surfaces_the_next_due()
    {
        await using (var context = CreateContext())
        {
            // Mine, open, due in 3 days -> Open + DueSoon.
            var dueSoon = NewTask(Me, Now.AddDays(3));

            // Mine, open, due yesterday -> Open + Overdue (not DueSoon: DueAt < Now fails the DueSoon lower bound).
            var overdue = NewTask(Me, Now.AddDays(-1));

            // Mine, open, due in 30 days -> Open only (past the due-soon window).
            var farOut = NewTask(Me, Now.AddDays(30));

            // Someone else's task, due in 2 days -> excluded entirely.
            var othersTask = NewTask(Other, Now.AddDays(2));

            context.Tasks.AddRange(dueSoon, overdue, farOut, othersTask);
            await context.SaveChangesAsync();
        }

        await using var readContext = CreateContext();
        var sut = new TaskRepository(readContext);
        var result = await sut.GetMineOverviewAsync(
            Me, Now, Now.AddDays(7), 5, CancellationToken.None);

        Assert.Equal(3, result.Open);
        Assert.Equal(1, result.Overdue);
        Assert.Equal(0, result.Blocked);
        Assert.Equal(1, result.DueSoonCount);
        Assert.Single(result.DueSoon);
        Assert.Equal("Medium", result.DueSoon[0].Priority);
        Assert.Equal("Pending", result.DueSoon[0].Status);
    }

    [Fact]
    public async Task Due_soon_list_is_ordered_by_due_date_and_truncated_by_take()
    {
        await using (var context = CreateContext())
        {
            var third = NewTask(Me, Now.AddDays(5));
            var first = NewTask(Me, Now.AddDays(1));
            var second = NewTask(Me, Now.AddDays(3));
            var beyondTake = NewTask(Me, Now.AddDays(6));

            context.Tasks.AddRange(third, first, second, beyondTake);
            await context.SaveChangesAsync();
        }

        await using var readContext = CreateContext();
        var sut = new TaskRepository(readContext);
        var result = await sut.GetMineOverviewAsync(
            Me, Now, Now.AddDays(7), 3, CancellationToken.None);

        Assert.Equal(4, result.DueSoonCount);
        Assert.Equal(3, result.DueSoon.Count);
        Assert.Equal(Now.AddDays(1), result.DueSoon[0].DueAt);
        Assert.Equal(Now.AddDays(3), result.DueSoon[1].DueAt);
        Assert.Equal(Now.AddDays(5), result.DueSoon[2].DueAt);
    }

    [Fact]
    public async Task Overdue_items_list_is_ordered_oldest_first()
    {
        await using (var context = CreateContext())
        {
            // Mine, open, due 2 days ago -> Overdue, second in the oldest-first list.
            var lateA = NewTask(Me, Now.AddDays(-2), "Late A");

            // Mine, open, due 5 days ago (older) -> Overdue, first in the oldest-first list.
            var lateB = NewTask(Me, Now.AddDays(-5), "Late B");

            context.Tasks.AddRange(lateA, lateB);
            await context.SaveChangesAsync();
        }

        await using var readContext = CreateContext();
        var sut = new TaskRepository(readContext);
        var result = await sut.GetMineOverviewAsync(
            Me, Now, Now.AddDays(7), 5, CancellationToken.None);

        Assert.Equal(2, result.Overdue);
        Assert.Empty(result.DueSoon);
        Assert.Equal(2, result.OverdueItems.Count);
        Assert.Equal("Late B", result.OverdueItems[0].Title);
        Assert.Equal("Late A", result.OverdueItems[1].Title);
        Assert.Equal(Now.AddDays(-5), result.OverdueItems[0].DueAt);
        Assert.Equal(Now.AddDays(-2), result.OverdueItems[1].DueAt);
        Assert.Equal("Medium", result.OverdueItems[0].Priority);
        Assert.Equal("Pending", result.OverdueItems[0].Status);
    }

    [Fact]
    public async Task Blocked_open_tasks_count_toward_blocked_and_still_count_as_open()
    {
        await using (var context = CreateContext())
        {
            var blocked = NewTask(Me, Now.AddDays(3));
            blocked.Block("waiting on the partner", null, Created);

            context.Tasks.Add(blocked);
            await context.SaveChangesAsync();
        }

        await using var readContext = CreateContext();
        var sut = new TaskRepository(readContext);
        var result = await sut.GetMineOverviewAsync(
            Me, Now, Now.AddDays(7), 5, CancellationToken.None);

        Assert.Equal(1, result.Open);
        Assert.Equal(1, result.Blocked);
    }

    // Create a task for `assignee` with the given due date; attach to a partner so RequireExactlyOneOwner holds.
    private TaskItem NewTask(Guid assignee, DateTimeOffset dueAt, string title = "t") =>
        TaskItem.Create(
            title, dueAt, Created, _taskType, assignee, TaskItemPriority.Medium,
            partnerId: _partner);
}
