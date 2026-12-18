using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Campaigns.Enums;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Queries.GetCampaignStatistics;

public sealed class GetCampaignStatisticsQueryHandler(ICampaignRepository repository)
    : IRequestHandler<GetCampaignStatisticsQuery, Result<CampaignStatisticsDto>>
{
    private readonly ICampaignRepository _repository = repository;

    public async ValueTask<Result<CampaignStatisticsDto>> Handle(
        GetCampaignStatisticsQuery request, CancellationToken cancellationToken)
    {
        var counts = await _repository.CountByStatusAsync(cancellationToken);

        // The database returns only the statuses that have rows. Filling in the rest is decided here, because it
        // is a statement about the response rather than about the data: a header renders a fixed set of chips, and
        // a client that had to seed the missing ones would have to know the status list — which is precisely what
        // it is asking the server for.
        IReadOnlyList<StatisticCountDto> byStatus = SmartEnum<CampaignStatus>.List
            .OrderBy(status => status.Value)
            .Select(status => new StatisticCountDto(
                status.Id, status.DisplayName, counts.TryGetValue(status, out var count) ? count : 0))
            .ToList();

        // Total is summed from the buckets rather than counted separately: one round-trip instead of two, and
        // `sum(byStatus) == total` holds by construction. Archived campaigns are in here — the list hides them by
        // default, statistics does not, so any narrower total stays derivable by subtraction.
        var total = byStatus.Sum(bucket => bucket.Count);

        return Result<CampaignStatisticsDto>.Success(new CampaignStatisticsDto(total, byStatus));
    }
}
