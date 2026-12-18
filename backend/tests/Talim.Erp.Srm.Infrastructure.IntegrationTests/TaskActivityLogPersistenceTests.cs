using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The task activity log against real Postgres: rows round-trip, the timeline reads newest-first with a total
/// that counts the whole log rather than the page, and an unknown task id is an empty page rather than an
/// error — the log being a separate aggregate keyed by id, with no foreign key to walk.
/// </summary>
public sealed class TaskActivityLogPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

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
    public async Task A_log_row_round_trips()
    {
        var taskId = Guid.NewGuid();

        await using (var context = CreateContext())
        {
            context.TaskActivityLogs.Add(
                TaskActivityLog.Create(taskId, "Cancelled", "Task cancelled: duplicate", Now));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var row = Assert.Single(await context.TaskActivityLogs.ToListAsync());

            Assert.Equal(taskId, row.TaskId);
            Assert.Equal("Cancelled", row.Action);
            Assert.Equal("Task cancelled: duplicate", row.Description);
            Assert.Equal(Now, row.OccurredOnUtc);
        }
    }

    /// <summary>The factory truncates rather than rejecting, so a reason long enough to overflow the column can
    /// never fail a write. The fixture used to compose an actor id in front of the reason and assert it
    /// survived the cut — that was the point of the ordering, and the ordering went when the actor became a
    /// field of the row rather than a prefix of its text.</summary>
    [Fact]
    public async Task An_overlong_description_is_truncated_rather_than_refused()
    {
        var reason = new string('x', 2000);

        await using var context = CreateContext();
        context.TaskActivityLogs.Add(TaskActivityLog.Create(
            Guid.NewGuid(), "Cancelled", $"Task cancelled: {reason}", Now));

        await context.SaveChangesAsync();

        var row = Assert.Single(await context.TaskActivityLogs.ToListAsync());
        Assert.Equal(TaskActivityLog.MaxDescriptionLength, row.Description.Length);
        Assert.StartsWith("Task cancelled: ", row.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_timeline_reads_newest_first_with_the_whole_total()
    {
        var taskId = Guid.NewGuid();

        await using (var context = CreateContext())
        {
            context.TaskActivityLogs.AddRange(
                TaskActivityLog.Create(taskId, "Created", "Task created.", Now),
                TaskActivityLog.Create(taskId, "InProgress", "Task started (in progress).", Now.AddHours(1)),
                TaskActivityLog.Create(taskId, "Completed", "Task completed.", Now.AddHours(2)),
                // Another task's row, to prove the filter is doing something.
                TaskActivityLog.Create(Guid.NewGuid(), "Created", "Task created.", Now.AddHours(3)));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new TaskActivityLogRepository(context);
            var spec = new TaskActivityByTaskIdSpecification(taskId, pageNumber: 1, pageSize: 2);

            var page = await repository.ListAsync(spec, CancellationToken.None);
            Assert.Equal(["Completed", "InProgress"], page.Select(r => r.Action));

            // CountAsync evaluates criteria-only: the total counts this task's whole log, not the page.
            Assert.Equal(3, await repository.CountAsync(spec, CancellationToken.None));
        }
    }

    [Fact]
    public async Task An_unknown_task_id_reads_as_an_empty_page()
    {
        await using var context = CreateContext();
        var repository = new TaskActivityLogRepository(context);
        var spec = new TaskActivityByTaskIdSpecification(Guid.NewGuid(), pageNumber: 1, pageSize: 20);

        Assert.Empty(await repository.ListAsync(spec, CancellationToken.None));
        Assert.Equal(0, await repository.CountAsync(spec, CancellationToken.None));
    }
}
