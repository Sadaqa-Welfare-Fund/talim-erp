using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeCampaignOverview;

/// <summary>The current user's campaign section. An internal composable, like the task and project sections:
/// identity and instant come from <c>GetMeOverviewQuery</c>.</summary>
public sealed record GetMeCampaignOverviewQuery(
    Guid UserId,
    DateTimeOffset NowUtc,
    DateTimeOffset DueSoonUntil,
    int DueSoonTake) : IRequest<Result<MeCampaignOverviewDto>>;
