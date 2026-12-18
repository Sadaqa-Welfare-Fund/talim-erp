using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Projects.Queries.GetProjectStatistics;

/// <summary>
/// The project statistics query. It carries no filter, no page and no sort: statistics describe the module's
/// whole set.
/// <para>
/// "No parameters" is not "no clock" — <c>delayed</c> is counted against an instant, and the endpoint's caller
/// cannot influence it, which is what keeps two simultaneous callers in agreement.
/// </para>
/// <para>
/// <paramref name="AsOf"/> is how a <b>composer</b> supplies that instant, not how a caller does. The overview
/// reads the clock once and passes the same moment to every module that needs one, so two clock-dependent
/// modules in one payload cannot disagree with each other or with the instant it publishes. The module's own
/// endpoint always leaves it null, and the handler reads its own <c>TimeProvider</c> — there is nobody above it
/// to pass one down. It is therefore an internal parameter; the HTTP contract still takes none.
/// </para>
/// </summary>
public sealed record GetProjectStatisticsQuery(DateTimeOffset? AsOf = null)
    : IRequest<Result<ProjectStatisticsDto>>;
