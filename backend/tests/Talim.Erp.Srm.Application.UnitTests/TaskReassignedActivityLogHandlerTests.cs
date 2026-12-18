using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Tasks.Events;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Events;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Pins the reassignment's permanent record: one `Reassigned` row at the event's moment, with no user id in
/// the prose — the house rule of the lifecycle handlers. The new assignee is readable from the task row, the
/// actor from the audit columns; the previous assignee lives only on the event, by design.
/// </summary>
public class TaskReassignedActivityLogHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 6, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task A_reassignment_appends_one_row_with_no_ids_in_the_text()
    {
        var (repository, rows) = CaptureLog();
        var taskId = Guid.NewGuid();
        var previousAssignee = Guid.NewGuid();
        var newAssignee = Guid.NewGuid();

        await new TaskReassignedDomainEventHandler(repository.Object).Handle(
            new TaskReassignedDomainEvent(taskId, Now, previousAssignee, newAssignee, "Collect the MoU"),
            CancellationToken.None);

        var row = Assert.Single(rows);
        Assert.Equal(taskId, row.TaskId);
        Assert.Equal("Reassigned", row.Action);
        Assert.Equal("Task reassigned.", row.Description);
        Assert.Equal(Now, row.OccurredOnUtc);
        Assert.DoesNotContain(previousAssignee.ToString(), row.Description, StringComparison.Ordinal);
        Assert.DoesNotContain(newAssignee.ToString(), row.Description, StringComparison.Ordinal);
    }

    private static (Mock<ITaskActivityLogRepository> Repository, List<TaskActivityLog> Rows) CaptureLog()
    {
        var rows = new List<TaskActivityLog>();
        var repository = new Mock<ITaskActivityLogRepository>();
        repository
            .Setup(r => r.AddAsync(It.IsAny<TaskActivityLog>(), It.IsAny<CancellationToken>()))
            .Callback((TaskActivityLog row, CancellationToken _) => rows.Add(row))
            .ReturnsAsync((TaskActivityLog row, CancellationToken _) => row);
        return (repository, rows);
    }
}
