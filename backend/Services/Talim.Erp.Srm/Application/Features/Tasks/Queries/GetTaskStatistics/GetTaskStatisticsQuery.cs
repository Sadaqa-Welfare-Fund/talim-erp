using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Tasks.Queries.GetTaskStatistics;

/// <summary>
/// The task statistics query. It carries no filter, no page and no sort: statistics describe the module's whole
/// set.
/// <para>
/// "No parameters" is not "no clock" — <c>overdue</c> is counted against an instant the endpoint's caller cannot
/// influence.
/// </para>
/// <para>
/// <paramref name="AsOf"/> is how a <b>composer</b> supplies that instant, not how a caller does. The overview
/// reads the clock once and passes the same moment to every module that needs one, so its two clock-dependent
/// members cannot disagree with each other or with the instant it publishes. This module's own endpoint always
/// leaves it null and the handler reads its own <c>TimeProvider</c>. It is an internal parameter; the HTTP
/// contract still takes none.
/// </para>
/// </summary>
public sealed record GetTaskStatisticsQuery(DateTimeOffset? AsOf = null)
    : IRequest<Result<TaskStatisticsDto>>;
