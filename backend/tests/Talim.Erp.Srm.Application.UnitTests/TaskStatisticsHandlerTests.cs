using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Tasks.Queries.GetTaskStatistics;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// What the handler adds on top of the repository's raw counts: the closed axes' missing members — owner kind
/// included, which is the point of that axis having a SmartEnum behind it despite no column — the open axes'
/// order and names, and the instant the overdue count is taken at.
/// </summary>
public class TaskStatisticsHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid Call = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Visit = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Urgent = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private readonly Mock<ITaskRepository> _repository = new();
    private readonly Mock<ITaskTypeRepository> _taskTypes = new();
    private readonly Mock<ITagRepository> _tags = new();

    private GetTaskStatisticsQueryHandler Handler(TaskStatisticCounts counts)
    {
        _repository
            .Setup(r => r.GetStatisticsAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(counts);

        _taskTypes
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Named(TaskType.Create("Call"), Call), Named(TaskType.Create("Visit"), Visit)]);
        _tags
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Named(Tag.Create("Urgent"), Urgent)]);

        return new GetTaskStatisticsQueryHandler(
            _repository.Object, _taskTypes.Object, _tags.Object, new FakeTimeProvider(Now));
    }

    /// <summary>Catalogue ids are database-assigned, so a fake needs the id forced to a known value.</summary>
    private static T Named<T>(T row, Guid id)
    {
        typeof(T).GetProperty("Id")!.SetValue(row, id);
        return row;
    }

    private static TaskStatisticCounts Counts(
        int total = 0,
        int blocked = 0,
        int overdue = 0,
        IReadOnlyDictionary<TaskItemStatus, int>? byStatus = null,
        IReadOnlyDictionary<TaskItemPriority, int>? byPriority = null,
        IReadOnlyDictionary<Guid, int>? byType = null,
        IReadOnlyDictionary<TaskOwnerKind, int>? byOwnerKind = null,
        IReadOnlyDictionary<Guid, int>? withTag = null) =>
        new(total, blocked, overdue,
            byStatus ?? new Dictionary<TaskItemStatus, int>(),
            byPriority ?? new Dictionary<TaskItemPriority, int>(),
            byType ?? new Dictionary<Guid, int>(),
            byOwnerKind ?? new Dictionary<TaskOwnerKind, int>(),
            withTag ?? new Dictionary<Guid, int>());

    [Fact]
    public async Task Closed_axes_carry_every_member_in_member_order()
    {
        var handler = Handler(Counts(
            total: 5,
            byStatus: new Dictionary<TaskItemStatus, int> { [TaskItemStatus.Pending] = 5 },
            byPriority: new Dictionary<TaskItemPriority, int> { [TaskItemPriority.Medium] = 5 }));

        var result = await handler.Handle(new GetTaskStatisticsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            ["Pending", "InProgress", "Completed", "Cancelled"], result.Value.ByStatus.Select(b => b.Id));
        Assert.Equal(["Low", "Medium", "High", "Urgent"], result.Value.ByPriority.Select(b => b.Id));
        Assert.Equal([5, 0, 0, 0], result.Value.ByStatus.Select(b => b.Count));
    }

    [Fact]
    public async Task Owner_kind_carries_all_four_members_in_the_declared_order()
    {
        var handler = Handler(Counts(
            total: 9,
            byOwnerKind: new Dictionary<TaskOwnerKind, int>
            {
                [TaskOwnerKind.Partner] = 4,
                [TaskOwnerKind.Project] = 5,
            }));

        var result = await handler.Handle(new GetTaskStatisticsQuery(), CancellationToken.None);

        // No column stores the kind, so the order and the empty members can only come from the SmartEnum — which
        // is why one exists for an axis that is never persisted.
        Assert.Equal(
            ["Partner", "Campaign", "Project", "Contact"], result.Value.ByOwnerKind.Select(b => b.Id));
        Assert.Equal([4, 0, 5, 0], result.Value.ByOwnerKind.Select(b => b.Count));
        Assert.Equal(result.Value.Total, result.Value.ByOwnerKind.Sum(b => b.Count));
    }

    [Fact]
    public async Task Open_axes_are_named_and_ordered_by_count()
    {
        var handler = Handler(Counts(
            total: 9,
            byType: new Dictionary<Guid, int> { [Call] = 3, [Visit] = 6 },
            withTag: new Dictionary<Guid, int> { [Urgent] = 4 }));

        var result = await handler.Handle(new GetTaskStatisticsQuery(), CancellationToken.None);

        Assert.Equal(["Visit", "Call"], result.Value.ByType.Select(b => b.Name));
        Assert.Equal([6, 3], result.Value.ByType.Select(b => b.Count));
        Assert.Equal("Urgent", Assert.Single(result.Value.WithTag).Name);
    }

    [Fact]
    public async Task Blocked_and_overdue_are_reported_as_they_come()
    {
        // Ten blocked, twenty overdue, and the overlap is not reconciled anywhere in the pipeline.
        var handler = Handler(Counts(total: 100, blocked: 10, overdue: 20));

        var result = await handler.Handle(new GetTaskStatisticsQuery(), CancellationToken.None);

        Assert.Equal(10, result.Value.Blocked);
        Assert.Equal(20, result.Value.Overdue);
    }

    [Fact]
    public async Task The_instant_reaches_the_repository()
    {
        DateTimeOffset? captured = null;
        _repository
            .Setup(r => r.GetStatisticsAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .Callback<DateTimeOffset, CancellationToken>((instant, _) => captured = instant)
            .ReturnsAsync(Counts());
        _taskTypes
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _tags
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var handler = new GetTaskStatisticsQueryHandler(
            _repository.Object, _taskTypes.Object, _tags.Object, new FakeTimeProvider(Now));

        await handler.Handle(new GetTaskStatisticsQuery(), CancellationToken.None);

        Assert.Equal(Now, captured);
    }

    [Fact]
    public async Task The_instant_is_echoed_as_generatedAt()
    {
        var handler = Handler(Counts(total: 5, overdue: 2));

        var result = await handler.Handle(new GetTaskStatisticsQuery(), CancellationToken.None);

        // `overdue` is only reproducible if the caller can see which instant produced it.
        Assert.Equal(Now, result.Value.GeneratedAt);
    }

    [Fact]
    public async Task A_supplied_instant_wins_over_the_module_clock()
    {
        // How the overview keeps its two clock-dependent members in agreement.
        var composed = new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);
        DateTimeOffset? captured = null;
        _repository
            .Setup(r => r.GetStatisticsAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .Callback<DateTimeOffset, CancellationToken>((instant, _) => captured = instant)
            .ReturnsAsync(Counts());
        _taskTypes
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _tags
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var handler = new GetTaskStatisticsQueryHandler(
            _repository.Object, _taskTypes.Object, _tags.Object, new FakeTimeProvider(Now));

        var result = await handler.Handle(new GetTaskStatisticsQuery(composed), CancellationToken.None);

        Assert.Equal(composed, captured);
        Assert.Equal(composed, result.Value.GeneratedAt);
    }

    [Fact]
    public async Task An_empty_module_still_returns_every_closed_member()
    {
        var handler = Handler(Counts());

        var result = await handler.Handle(new GetTaskStatisticsQuery(), CancellationToken.None);

        Assert.Equal(0, result.Value.Total);
        Assert.Equal(4, result.Value.ByStatus.Count);
        Assert.Equal(4, result.Value.ByPriority.Count);
        Assert.Equal(4, result.Value.ByOwnerKind.Count);
        Assert.Empty(result.Value.ByType);
        Assert.Empty(result.Value.WithTag);
    }

    /// <summary>A clock pinned to one instant, as the project and task handler tests keep their own.</summary>
    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
