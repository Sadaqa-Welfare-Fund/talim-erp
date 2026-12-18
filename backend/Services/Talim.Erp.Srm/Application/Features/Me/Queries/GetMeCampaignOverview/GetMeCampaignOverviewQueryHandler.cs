using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeCampaignOverview;

public sealed class GetMeCampaignOverviewQueryHandler(ICampaignRepository repository)
    : IRequestHandler<GetMeCampaignOverviewQuery, Result<MeCampaignOverviewDto>>
{
    private readonly ICampaignRepository _repository = repository;

    public async ValueTask<Result<MeCampaignOverviewDto>> Handle(
        GetMeCampaignOverviewQuery request, CancellationToken cancellationToken)
    {
        var mine = await _repository.GetMineOverviewAsync(
            request.UserId, request.NowUtc, request.DueSoonUntil, request.DueSoonTake, cancellationToken);

        return Result<MeCampaignOverviewDto>.Success(new MeCampaignOverviewDto(
            mine.Total,
            mine.Active,
            mine.Delayed,
            mine.DueSoonCount,
            [.. mine.DueSoon.Select(r => new MeCampaignDueSoonDto(r.Id, r.Name, r.EndDate, r.Status))]));
    }
}
