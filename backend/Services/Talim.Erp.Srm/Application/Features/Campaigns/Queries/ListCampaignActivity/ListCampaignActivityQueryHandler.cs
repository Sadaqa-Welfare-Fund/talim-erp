using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Campaigns.Specifications;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Queries.ListCampaignActivity;

public sealed class ListCampaignActivityQueryHandler(
    ICampaignActivityLogRepository repository,
    IActivityActorNameResolver actors)
    : IRequestHandler<ListCampaignActivityQuery, Result<PaginationResult<CampaignActivityLogDto>>>
{
    private readonly ICampaignActivityLogRepository _repository = repository;
    private readonly IActivityActorNameResolver _actors = actors;

    public async ValueTask<Result<PaginationResult<CampaignActivityLogDto>>> Handle(
        ListCampaignActivityQuery request, CancellationToken cancellationToken)
    {
        var spec = new CampaignActivityByCampaignIdSpecification(
            request.CampaignId, request.PageNumber, request.PageSize);

        var logs = await _repository.ListAsync(spec, cancellationToken);

        // Same spec for the total: Ardalis CountAsync evaluates criteria-only, so the count reflects the whole
        // log for the campaign, not the page window.
        var totalCount = await _repository.CountAsync(spec, cancellationToken);

        // One lookup for the page's actors, never one per row — and none at all for a page whose rows carry no
        // stamp. Resolved here rather than inside the Select so the projection below stays pure.
        var actorNames = await _actors.ResolveForListAsync(logs.Select(log => log.CreatedBy), cancellationToken);

        IReadOnlyCollection<CampaignActivityLogDto> items = logs
            .Select(log => new CampaignActivityLogDto(
                log.Id, log.Action, log.Description, log.OccurredOnUtc,
                actorNames.ActorFor(log.CreatedBy), log.CreatedBy))
            .ToList();

        return Result<PaginationResult<CampaignActivityLogDto>>.Success(
            new PaginationResult<CampaignActivityLogDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
