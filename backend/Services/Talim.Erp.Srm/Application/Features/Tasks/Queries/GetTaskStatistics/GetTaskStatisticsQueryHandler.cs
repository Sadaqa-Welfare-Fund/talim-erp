using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.SharedKernel.Catalogues;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Tasks.Enums;

namespace Talim.Erp.Srm.Application.Features.Tasks.Queries.GetTaskStatistics;

public sealed class GetTaskStatisticsQueryHandler(
    ITaskRepository repository,
    ITaskTypeRepository taskTypes,
    ITagRepository tags,
    TimeProvider timeProvider)
    : IRequestHandler<GetTaskStatisticsQuery, Result<TaskStatisticsDto>>
{
    private readonly ITaskRepository _repository = repository;
    private readonly ITaskTypeRepository _taskTypes = taskTypes;
    private readonly ITagRepository _tags = tags;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async ValueTask<Result<TaskStatisticsDto>> Handle(
        GetTaskStatisticsQuery request, CancellationToken cancellationToken)
    {
        // The composer's instant when there is one, this module's own clock otherwise — the same arrangement the
        // project statistics use, and for the same reason: inside the overview both must count against one
        // moment, and alone this module chooses its own.
        var nowUtc = request.AsOf ?? _timeProvider.GetUtcNow();

        var counts = await _repository.GetStatisticsAsync(nowUtc, cancellationToken);

        // One lookup per catalogue for the whole response, over the ids actually in use. Each repository
        // short-circuits an empty id set, so an axis with no values costs no query. Owner kind needs none — the
        // names come from the SmartEnum, since nothing stores them.
        var typeNames = (await _taskTypes.ListByIdsAsync(counts.ByType.Keys, cancellationToken))
            .ToDictionary(row => row.Id, row => row.Name);
        var tagNames = (await _tags.ListByIdsAsync(counts.WithTag.Keys, cancellationToken))
            .ToDictionary(row => row.Id, row => row.Name);

        return Result<TaskStatisticsDto>.Success(new TaskStatisticsDto(
            nowUtc,
            counts.Total,
            counts.Blocked,
            counts.Overdue,
            Closed(SmartEnum<TaskItemStatus>.List, counts.ByStatus),
            Closed(SmartEnum<TaskItemPriority>.List, counts.ByPriority),
            Open(counts.ByType, typeNames),
            Closed(SmartEnum<TaskOwnerKind>.List, counts.ByOwnerKind),
            Open(counts.WithTag, tagNames)));
    }

    /// <summary>
    /// A closed axis: every member, in member order, with the ones the database had no rows for filled in at
    /// zero. Owner kind goes through here like any other closed axis — the only difference is that its members
    /// describe a shape of the model rather than the contents of a column.
    /// </summary>
    private static IReadOnlyList<StatisticCountDto> Closed<TEnum>(
        IReadOnlyCollection<TEnum> members, IReadOnlyDictionary<TEnum, int> counts)
        where TEnum : SmartEnum<TEnum>, ICatalogue =>
        [.. members
            .OrderBy(member => member.Value)
            .Select(member => new StatisticCountDto(
                member.Id, member.DisplayName, counts.TryGetValue(member, out var count) ? count : 0))];

    /// <summary>
    /// An open axis: only the values in use, largest first, ties broken by name so the order is total and does
    /// not reshuffle between requests. A value whose catalogue row cannot be named falls back to its id rather
    /// than being dropped — the count is real, and dropping it would silently change what the numbers add up to.
    /// </summary>
    private static IReadOnlyList<StatisticCountDto> Open(
        IReadOnlyDictionary<Guid, int> counts, IReadOnlyDictionary<Guid, string> names) =>
        [.. counts
            .Select(entry => new StatisticCountDto(
                entry.Key.ToString(),
                names.TryGetValue(entry.Key, out var name) ? name : entry.Key.ToString(),
                entry.Value))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Name, StringComparer.Ordinal)];
}
