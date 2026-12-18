using Ardalis.Result;
using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Tasks.Commands.ChangeTaskStatus;
using Talim.Erp.Srm.Application.Features.Tasks.Commands.SetTaskBlock;
using Talim.Erp.Srm.Application.Features.Tasks.Events;
using Talim.Erp.Srm.Application.Features.Tasks.Mappers;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Domain.Tasks.Events;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The status router and the block endpoint's handler: the target name reaches the right transition, the actor
/// comes from the request context rather than the payload, and the two kinds of "no" stay distinguishable — an
/// unknown name is a validation error, an illegal move is the domain's business-rule violation.
/// </summary>
public class TaskStatusMachineHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Due = Now.AddDays(5);

    private readonly Mock<ITaskRepository> _repository = new();
    private readonly Mock<ITaskCatalogueNameResolver> _names = new();
    private readonly CurrentUserContext _currentUser = new();
    private readonly TimeProvider _clock = new FakeTimeProvider(Now);
    private readonly Guid _actor = Guid.NewGuid();

    public TaskStatusMachineHandlerTests()
    {
        _currentUser.Resolve(_actor);
        _names.Setup(r => r.ResolveAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TaskCatalogueNames.Empty);
    }

    private static TaskItem Pending() =>
        TaskItem.Create("Call", Due, Now, Guid.NewGuid(), Guid.NewGuid(), TaskItemPriority.Medium,
            partnerId: Guid.NewGuid());

    private TaskItem Tracked(TaskItem task)
    {
        _repository.Setup(r => r.GetWithTagsAsync(task.Id, It.IsAny<CancellationToken>())).ReturnsAsync(task);
        return task;
    }

    private ChangeTaskStatusCommandHandler StatusHandler() =>
        new(_repository.Object, _names.Object, _currentUser, _clock);

    private SetTaskBlockCommandHandler BlockHandler() =>
        new(_repository.Object, _names.Object, _currentUser, _clock);

    // ── The router ────────────────────────────────────────────────────────────

    [Fact]
    public async Task InProgress_reaches_Start()
    {
        var task = Tracked(Pending());

        var result = await StatusHandler().Handle(
            new ChangeTaskStatusCommand(task.Id, "InProgress"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(TaskItemStatus.InProgress, task.Status);
        Assert.Equal("InProgress", result.Value.Status.Id);
    }

    [Fact]
    public async Task Completed_reaches_Complete()
    {
        var task = Pending();
        task.Start(Now);
        Tracked(task);

        var result = await StatusHandler().Handle(
            new ChangeTaskStatusCommand(task.Id, "Completed"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(Now, task.CompletedOnUtc);
    }

    /// <summary>The acting user is taken from the request context, never from the payload — the command has no
    /// field for it, and this is what proves the handler wires the seam.</summary>
    [Fact]
    public async Task Cancelled_reaches_Cancel_with_the_actor_from_the_context()
    {
        var task = Tracked(Pending());

        var result = await StatusHandler().Handle(
            new ChangeTaskStatusCommand(task.Id, "Cancelled", "duplicate"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(_actor, task.CancelledByUserId);
        Assert.Equal("duplicate", task.CancellationReason);
    }

    [Fact]
    public async Task The_status_name_is_case_insensitive()
    {
        var task = Tracked(Pending());

        var result = await StatusHandler().Handle(
            new ChangeTaskStatusCommand(task.Id, "inprogress"), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    /// <summary>A task is born Pending and never returns, so naming it as a target is a request that cannot be
    /// honoured — reported as invalid rather than silently ignored.</summary>
    [Fact]
    public async Task Pending_is_not_a_reachable_target()
    {
        var task = Pending();
        task.Start(Now);
        Tracked(task);

        var result = await StatusHandler().Handle(
            new ChangeTaskStatusCommand(task.Id, "Pending"), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == nameof(ChangeTaskStatusCommand.Status));
        Assert.Equal(TaskItemStatus.InProgress, task.Status);
    }

    /// <summary>An illegal move is the aggregate's answer, not the validator's — the pipeline turns the domain
    /// exception into a 400, and the two kinds of refusal stay distinguishable to a caller.</summary>
    [Fact]
    public async Task An_illegal_move_surfaces_as_a_business_rule_violation()
    {
        var task = Tracked(Pending());

        await Assert.ThrowsAsync<BusinessRuleViolationException>(() =>
            StatusHandler().Handle(new ChangeTaskStatusCommand(task.Id, "Completed"), CancellationToken.None).AsTask());

        Assert.Equal(TaskItemStatus.Pending, task.Status);
    }

    [Fact]
    public async Task An_unknown_task_returns_not_found()
    {
        _repository.Setup(r => r.GetWithTagsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((TaskItem?)null);

        var result = await StatusHandler().Handle(
            new ChangeTaskStatusCommand(Guid.NewGuid(), "InProgress"), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    // ── The block endpoint ────────────────────────────────────────────────────

    [Fact]
    public async Task The_block_command_routes_on_the_flag()
    {
        var task = Tracked(Pending());

        var blocked = await BlockHandler().Handle(
            new SetTaskBlockCommand(task.Id, IsBlocked: true, "waiting"), CancellationToken.None);

        Assert.True(blocked.IsSuccess);
        Assert.True(task.IsBlocked);
        Assert.Equal(_actor, task.BlockedByUserId);
        Assert.True(blocked.Value.IsBlocked);

        var unblocked = await BlockHandler().Handle(
            new SetTaskBlockCommand(task.Id, IsBlocked: false), CancellationToken.None);

        Assert.True(unblocked.IsSuccess);
        Assert.False(task.IsBlocked);
        Assert.False(unblocked.Value.IsBlocked);
    }

    [Fact]
    public async Task Blocking_an_unknown_task_returns_not_found()
    {
        _repository.Setup(r => r.GetWithTagsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((TaskItem?)null);

        var result = await BlockHandler().Handle(
            new SetTaskBlockCommand(Guid.NewGuid(), IsBlocked: true), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    // ── The log descriptions ──────────────────────────────────────────────────

    /// <summary>The description records the reason and nothing about who. Attribution lives in the row's
    /// <c>actor</c> field and in <c>TaskItem.CancelledByUserId</c>, both of which name the user; a bare id
    /// composed into stored text would be a third copy in the one form no client renders and no read repairs,
    /// the log being append-only.
    /// <para>
    /// The event still carries its actor — the assertion is that the handler does not put it in the text, not
    /// that the actor stopped existing.
    /// </para></summary>
    [Fact]
    public async Task The_cancellation_description_records_the_reason_and_no_actor()
    {
        var log = CaptureLog();
        var taskId = Guid.NewGuid();

        await new TaskCancelledDomainEventHandler(log.Repository.Object).Handle(
            new TaskCancelledDomainEvent(taskId, Now, _actor, "duplicate of the other one"),
            CancellationToken.None);

        var row = Assert.Single(log.Rows);
        Assert.Equal("Cancelled", row.Action);
        Assert.Equal("Task cancelled: duplicate of the other one", row.Description);
        Assert.DoesNotContain(_actor.ToString(), row.Description, StringComparison.Ordinal);
    }

    /// <summary>Truncation is the guarantee that survived the actor-ordering rule: a reason long enough to
    /// overflow the column can never fail a write. It used to be asserted alongside "and the attribution is
    /// still there", which was the reason the actor led the string; the actor is a field now, so what is
    /// checked here is that it is <em>absent</em> from the text and the truncation still holds.</summary>
    [Fact]
    public async Task An_overlong_reason_truncates_and_carries_no_actor()
    {
        var log = CaptureLog();

        await new TaskBlockedDomainEventHandler(log.Repository.Object).Handle(
            new TaskBlockedDomainEvent(Guid.NewGuid(), Now, _actor, new string('x', 2000)),
            CancellationToken.None);

        var row = Assert.Single(log.Rows);
        Assert.Equal(TaskActivityLog.MaxDescriptionLength, row.Description.Length);
        Assert.DoesNotContain(_actor.ToString(), row.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_transition_with_neither_actor_nor_reason_still_reads()
    {
        var log = CaptureLog();

        await new TaskCancelledDomainEventHandler(log.Repository.Object).Handle(
            new TaskCancelledDomainEvent(Guid.NewGuid(), Now, null, null), CancellationToken.None);

        Assert.Equal("Task cancelled.", Assert.Single(log.Rows).Description);
    }

    /// <summary>The handlers append and stop: the commit is TransactionBehavior's, so a handler that saved for
    /// itself would break the atomicity between the row and the state change.</summary>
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

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
