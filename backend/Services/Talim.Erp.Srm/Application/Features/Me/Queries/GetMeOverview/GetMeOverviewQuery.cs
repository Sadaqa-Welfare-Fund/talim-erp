using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeOverview;

/// <summary>
/// The composite personal dashboard. Carries nothing on the wire: the handler resolves the current user from
/// <c>ICurrentUserContext</c> and reads the clock once, the way the notifications inbox query does. An
/// unprovisioned caller (no local user yet) yields an empty dashboard, not an error.
/// </summary>
public sealed record GetMeOverviewQuery : IRequest<Result<MeOverviewDto>>;
