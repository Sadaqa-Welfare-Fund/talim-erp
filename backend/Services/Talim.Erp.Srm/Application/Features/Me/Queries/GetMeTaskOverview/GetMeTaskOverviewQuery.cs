using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeTaskOverview;

/// <summary>
/// The current user's task section. An internal composable: the identity and the instant are resolved once by
/// <c>GetMeOverviewQuery</c> and passed in, the way the overview passes its instant to each module's statistics
/// query. Not exposed as its own endpoint today.
/// </summary>
public sealed record GetMeTaskOverviewQuery(
    Guid UserId,
    DateTimeOffset NowUtc,
    DateTimeOffset DueSoonUntil,
    int DueSoonTake) : IRequest<Result<MeTaskOverviewDto>>;
