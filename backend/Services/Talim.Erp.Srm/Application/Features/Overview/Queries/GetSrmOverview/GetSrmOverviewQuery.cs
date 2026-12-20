using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Overview.Queries.GetSrmOverview;

/// <summary>
/// The composite statistics query. <paramref name="Modules"/> is the set to dispatch — already resolved by the
/// endpoint against both what the caller asked for and what they may read.
/// <para>
/// The resolution happens above this query rather than inside it because the two failure modes are HTTP
/// concerns: an unknown module name is a 400, and naming a module the caller cannot read is a 403. By the time
/// this runs, every module in the set is one that exists and that the caller is entitled to see, so the handler
/// has no decisions left to make about access.
/// </para>
/// <para>
/// An empty set is valid and yields a response with a timestamp and no members — a caller holding
/// <c>srm.access</c> and no module read asked for what was available, and nothing was.
/// </para>
/// </summary>
public sealed record GetSrmOverviewQuery(IReadOnlyCollection<SrmModule> Modules)
    : IRequest<Result<SrmOverviewDto>>;
