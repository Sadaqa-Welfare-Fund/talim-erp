using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeProjectOverview;

/// <summary>
/// The current user's project section. An internal composable, like <c>GetMeTaskOverviewQuery</c>: identity and
/// instant come from <c>GetMeOverviewQuery</c>.
/// </summary>
public sealed record GetMeProjectOverviewQuery(
    Guid UserId,
    DateTimeOffset NowUtc,
    DateTimeOffset DueSoonUntil,
    int DueSoonTake) : IRequest<Result<MeProjectOverviewDto>>;
