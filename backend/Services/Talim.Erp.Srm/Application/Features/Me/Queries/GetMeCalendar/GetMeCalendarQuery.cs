using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeCalendar;

/// <summary>
/// The current user's calendar over the half-open window <c>[From, To)</c>. The bounds are nullable because the
/// endpoint binds them that way — a missing parameter is null, not <c>default</c> — and the validator refuses null.
/// <see cref="ReadableModules"/> is resolved by the endpoint from the caller's read permissions; the handler holds
/// no permission logic and asks only Tasks, Projects and Campaigns among them. Identity and clock are read inside
/// the handler, as <c>GetMeOverviewQuery</c> does.
/// </summary>
public sealed record GetMeCalendarQuery(
    DateTimeOffset? From,
    DateTimeOffset? To,
    IReadOnlyCollection<SrmModule> ReadableModules) : IRequest<Result<MeCalendarDto>>
{
    /// <summary>The widest window a caller may ask for: a month with slack. The read has no paging, so this is
    /// what bounds it.</summary>
    public const int MaxSpanDays = 62;
}
