using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Contacts.Specifications;

namespace Talim.Erp.Srm.Application.Features.Contacts.Queries.ListContactActivity;

public sealed class ListContactActivityQueryHandler(
    IContactActivityLogRepository repository,
    IActivityActorNameResolver actors)
    : IRequestHandler<ListContactActivityQuery, Result<PaginationResult<ContactActivityLogDto>>>
{
    public async ValueTask<Result<PaginationResult<ContactActivityLogDto>>> Handle(
        ListContactActivityQuery request, CancellationToken cancellationToken)
    {
        var spec = new ContactActivityByContactIdSpecification(
            request.ContactId, request.PageNumber, request.PageSize);

        var logs = await repository.ListAsync(spec, cancellationToken);
        var totalCount = await repository.CountAsync(spec, cancellationToken);

        // One lookup for the page's actors, never one per row — and none at all for a page whose rows carry no
        // stamp. Resolved here rather than inside the Select so the projection below stays pure.
        var actorNames = await actors.ResolveForListAsync(logs.Select(log => log.CreatedBy), cancellationToken);

        IReadOnlyCollection<ContactActivityLogDto> items = logs
            .Select(log => new ContactActivityLogDto(
                log.Id, log.Action, log.Description, log.OccurredOnUtc,
                actorNames.ActorFor(log.CreatedBy), log.CreatedBy))
            .ToList();

        return Result<PaginationResult<ContactActivityLogDto>>.Success(
            new PaginationResult<ContactActivityLogDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
