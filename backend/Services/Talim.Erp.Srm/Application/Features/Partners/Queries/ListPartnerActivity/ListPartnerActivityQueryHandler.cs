using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Partners.Specifications;

namespace Talim.Erp.Srm.Application.Features.Partners.Queries.ListPartnerActivity;

public sealed class ListPartnerActivityQueryHandler(
    IPartnerActivityLogRepository repository,
    IActivityActorNameResolver actors)
    : IRequestHandler<ListPartnerActivityQuery, Result<PaginationResult<PartnerActivityLogDto>>>
{
    private readonly IPartnerActivityLogRepository _repository = repository;
    private readonly IActivityActorNameResolver _actors = actors;

    public async ValueTask<Result<PaginationResult<PartnerActivityLogDto>>> Handle(
        ListPartnerActivityQuery request, CancellationToken cancellationToken)
    {
        var spec = new PartnerActivityByPartnerIdSpecification(
            request.PartnerId, request.PageNumber, request.PageSize);

        var logs = await _repository.ListAsync(spec, cancellationToken);

        // Same spec for the total: Ardalis CountAsync evaluates criteria-only, so the count reflects the whole
        // log for the partner, not the page window.
        var totalCount = await _repository.CountAsync(spec, cancellationToken);

        // One lookup for the page's actors, never one per row — and none at all for a page whose rows carry no
        // stamp. Resolved here rather than inside the Select so the projection below stays pure.
        var actorNames = await _actors.ResolveForListAsync(logs.Select(log => log.CreatedBy), cancellationToken);

        IReadOnlyCollection<PartnerActivityLogDto> items = logs
            .Select(log => new PartnerActivityLogDto(
                log.Id, log.Action, log.Description, log.OccurredOnUtc,
                actorNames.ActorFor(log.CreatedBy), log.CreatedBy))
            .ToList();

        return Result<PaginationResult<PartnerActivityLogDto>>.Success(
            new PaginationResult<PartnerActivityLogDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
