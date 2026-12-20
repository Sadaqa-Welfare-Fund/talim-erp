using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeCampaignOverview;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeProjectOverview;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeTaskOverview;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeOverview;

/// <summary>
/// Reads the clock and the current user once, then fans out to the three sections — the shape
/// <c>GetSrmOverviewQueryHandler</c> uses for the system overview, here with one instant and one user id passed
/// to all three. Sequential dispatch: EF's DbContext is not thread-safe, and this is the least latency-sensitive
/// endpoint. A null current user is a provisioning state, not a fault, so it returns an empty dashboard.
/// </summary>
public sealed class GetMeOverviewQueryHandler(
    IMediator mediator, TimeProvider timeProvider, ICurrentUserContext currentUser)
    : IRequestHandler<GetMeOverviewQuery, Result<MeOverviewDto>>
{
    private readonly IMediator _mediator = mediator;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ICurrentUserContext _currentUser = currentUser;

    public async ValueTask<Result<MeOverviewDto>> Handle(
        GetMeOverviewQuery request, CancellationToken cancellationToken)
    {
        var generatedAt = _timeProvider.GetUtcNow();

        // No local user yet — an authenticated caller the mirror has not provisioned. An empty dashboard is the
        // truth about how much of their work exists, and beats making a first login look broken.
        if (_currentUser.LocalUserId is not { } userId)
        {
            return Result<MeOverviewDto>.Success(Empty(generatedAt));
        }

        var dueSoonUntil = generatedAt.AddDays(MeOverviewDefaults.DueSoonWindowDays);

        var tasks = await _mediator.Send(
            new GetMeTaskOverviewQuery(userId, generatedAt, dueSoonUntil, MeOverviewDefaults.DueSoonTake),
            cancellationToken);
        var projects = await _mediator.Send(
            new GetMeProjectOverviewQuery(userId, generatedAt, dueSoonUntil, MeOverviewDefaults.DueSoonTake),
            cancellationToken);
        var campaigns = await _mediator.Send(
            new GetMeCampaignOverviewQuery(userId, generatedAt, dueSoonUntil, MeOverviewDefaults.DueSoonTake),
            cancellationToken);

        return Result<MeOverviewDto>.Success(
            new MeOverviewDto(generatedAt, tasks.Value, projects.Value, campaigns.Value));
    }

    private static MeOverviewDto Empty(DateTimeOffset generatedAt) =>
        new(generatedAt,
            new MeTaskOverviewDto(0, 0, 0, 0, [], []),
            new MeProjectOverviewDto(0, 0, 0, 0, []),
            new MeCampaignOverviewDto(0, 0, 0, 0, []));
}
