using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeCalendar;

/// <summary>
/// Reads the clock and the current user once, asks each readable module's repository for the caller's rows in the
/// window, then merges and orders them (date, kind, id). Sequential, not parallel: the three repositories share
/// one DbContext, which is not thread-safe — the same reason <c>GetMeOverviewQueryHandler</c> dispatches in turn.
/// A null current user is a provisioning state, not a fault: an empty calendar. The <c>srm.access</c> policy already
/// refuses such a caller at the HTTP level; this guard is defense in depth.
/// </summary>
public sealed class GetMeCalendarQueryHandler(
    ITaskRepository tasks,
    IProjectRepository projects,
    ICampaignRepository campaigns,
    TimeProvider timeProvider,
    ICurrentUserContext currentUser)
    : IRequestHandler<GetMeCalendarQuery, Result<MeCalendarDto>>
{
    private readonly ITaskRepository _tasks = tasks;
    private readonly IProjectRepository _projects = projects;
    private readonly ICampaignRepository _campaigns = campaigns;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ICurrentUserContext _currentUser = currentUser;

    public async ValueTask<Result<MeCalendarDto>> Handle(
        GetMeCalendarQuery request, CancellationToken cancellationToken)
    {
        // The validator has refused null bounds before this runs.
        var from = request.From!.Value;
        var to = request.To!.Value;

        if (_currentUser.LocalUserId is not { } userId)
        {
            return Result<MeCalendarDto>.Success(Dto(from, to, []));
        }

        var nowUtc = _timeProvider.GetUtcNow();
        var rows = new List<MeCalendarRow>();

        if (request.ReadableModules.Contains(SrmModule.Tasks))
        {
            rows.AddRange(await _tasks.GetMineCalendarAsync(userId, from, to, nowUtc, cancellationToken));
        }

        if (request.ReadableModules.Contains(SrmModule.Projects))
        {
            rows.AddRange(await _projects.GetMineCalendarAsync(userId, from, to, nowUtc, cancellationToken));
        }

        if (request.ReadableModules.Contains(SrmModule.Campaigns))
        {
            rows.AddRange(await _campaigns.GetMineCalendarAsync(userId, from, to, nowUtc, cancellationToken));
        }

        var items = rows
            .OrderBy(r => r.Date)
            .ThenBy(r => r.Kind, StringComparer.Ordinal)
            .ThenBy(r => r.Id)
            .Select(r => new MeCalendarItemDto(
                r.Kind, r.Id, r.Title, r.Date, r.DateKind, r.Status, r.IsOverdue, r.Priority, r.IsBlocked,
                r.IsPaused))
            .ToList();

        return Result<MeCalendarDto>.Success(Dto(from, to, items));
    }

    /// <summary>The window is echoed in UTC, whatever offset the caller sent it in.</summary>
    private static MeCalendarDto Dto(
        DateTimeOffset from, DateTimeOffset to, IReadOnlyList<MeCalendarItemDto> items) =>
        new(from.ToUniversalTime(), to.ToUniversalTime(), items);
}
