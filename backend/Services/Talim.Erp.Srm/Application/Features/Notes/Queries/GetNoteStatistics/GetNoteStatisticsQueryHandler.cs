using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Notes.Enums;

namespace Talim.Erp.Srm.Application.Features.Notes.Queries.GetNoteStatistics;

public sealed class GetNoteStatisticsQueryHandler(INoteRepository repository)
    : IRequestHandler<GetNoteStatisticsQuery, Result<NoteStatisticsDto>>
{
    private readonly INoteRepository _repository = repository;

    public async ValueTask<Result<NoteStatisticsDto>> Handle(
        GetNoteStatisticsQuery request, CancellationToken cancellationToken)
    {
        var counts = await _repository.GetStatisticsAsync(cancellationToken);

        // No catalogue lookups here, unlike every other module: the only axis is derived, and its names come from
        // the SmartEnum that exists precisely because no column holds them.
        IReadOnlyList<StatisticCountDto> byOwnerKind = SmartEnum<NoteOwnerKind>.List
            .OrderBy(kind => kind.Value)
            .Select(kind => new StatisticCountDto(
                kind.Id, kind.DisplayName, counts.ByOwnerKind.TryGetValue(kind, out var count) ? count : 0))
            .ToList();

        // Retracted is carried through untouched and never folded into the total: it counts notes no read can
        // see, which is the one thing that would make `total` disagree with the list.
        return Result<NoteStatisticsDto>.Success(
            new NoteStatisticsDto(counts.Total, counts.Retracted, byOwnerKind));
    }
}
