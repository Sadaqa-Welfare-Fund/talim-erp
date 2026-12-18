using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Tasks.Specifications;

namespace Talim.Erp.Srm.Application.Features.Tasks.Queries.ListTaskActivity;

/// <summary>The task's timeline, newest first. The log is a separate aggregate keyed by task id, so an unknown
/// task reads as an empty page rather than a not-found: there is no task to miss on this query's side.</summary>
public sealed class ListTaskActivityQueryHandler(
    ITaskActivityLogRepository repository,
    IActivityActorNameResolver actors)
    : IRequestHandler<ListTaskActivityQuery, Result<PaginationResult<TaskActivityLogDto>>>
{
    public async ValueTask<Result<PaginationResult<TaskActivityLogDto>>> Handle(
        ListTaskActivityQuery request, CancellationToken ct)
    {
        var spec = new TaskActivityByTaskIdSpecification(request.TaskId, request.PageNumber, request.PageSize);

        var entries = await repository.ListAsync(spec, ct);
        var total = await repository.CountAsync(spec, ct);

        // One lookup for the page's actors, never one per row — and none at all for a page whose rows carry no
        // stamp. Resolved here rather than inside the Select so the projection below stays pure.
        var actorNames = await actors.ResolveForListAsync(entries.Select(e => e.CreatedBy), ct);

        IReadOnlyCollection<TaskActivityLogDto> items = entries
            .Select(e => new TaskActivityLogDto(
                e.Id, e.Action, e.Description, e.OccurredOnUtc, actorNames.ActorFor(e.CreatedBy), e.CreatedBy))
            .ToList();

        return Result<PaginationResult<TaskActivityLogDto>>.Success(
            new PaginationResult<TaskActivityLogDto>(items, total, request.PageNumber, request.PageSize));
    }
}
