using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeTaskOverview;

public sealed class GetMeTaskOverviewQueryHandler(ITaskRepository repository)
    : IRequestHandler<GetMeTaskOverviewQuery, Result<MeTaskOverviewDto>>
{
    private readonly ITaskRepository _repository = repository;

    public async ValueTask<Result<MeTaskOverviewDto>> Handle(
        GetMeTaskOverviewQuery request, CancellationToken cancellationToken)
    {
        var mine = await _repository.GetMineOverviewAsync(
            request.UserId, request.NowUtc, request.DueSoonUntil, request.DueSoonTake, cancellationToken);

        return Result<MeTaskOverviewDto>.Success(new MeTaskOverviewDto(
            mine.Open,
            mine.Overdue,
            mine.Blocked,
            mine.DueSoonCount,
            [.. mine.DueSoon.Select(r => new MeTaskDueSoonDto(r.Id, r.Title, r.DueAt, r.Priority, r.Status))],
            [.. mine.OverdueItems.Select(r => new MeTaskDueSoonDto(r.Id, r.Title, r.DueAt, r.Priority, r.Status))]));
    }
}
