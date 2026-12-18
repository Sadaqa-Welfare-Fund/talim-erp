using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeProjectOverview;

public sealed class GetMeProjectOverviewQueryHandler(IProjectRepository repository)
    : IRequestHandler<GetMeProjectOverviewQuery, Result<MeProjectOverviewDto>>
{
    private readonly IProjectRepository _repository = repository;

    public async ValueTask<Result<MeProjectOverviewDto>> Handle(
        GetMeProjectOverviewQuery request, CancellationToken cancellationToken)
    {
        var mine = await _repository.GetMineOverviewAsync(
            request.UserId, request.NowUtc, request.DueSoonUntil, request.DueSoonTake, cancellationToken);

        return Result<MeProjectOverviewDto>.Success(new MeProjectOverviewDto(
            mine.Total,
            mine.Active,
            mine.Delayed,
            mine.DueSoonCount,
            [.. mine.DueSoon.Select(r => new MeProjectDueSoonDto(r.Id, r.Title, r.EndDate, r.Status))]));
    }
}
