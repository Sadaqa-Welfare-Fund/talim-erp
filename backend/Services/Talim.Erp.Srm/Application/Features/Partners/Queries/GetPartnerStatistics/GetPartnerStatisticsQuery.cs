using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Partners.Queries.GetPartnerStatistics;

/// <summary>
/// The partner statistics query. It carries nothing: statistics describe the module's whole set, so there is no
/// filter, no page and no sort, and every caller gets the same answer — the rule the `statistics-api` capability
/// states for every module.
/// </summary>
public sealed record GetPartnerStatisticsQuery : IRequest<Result<PartnerStatisticsDto>>;
