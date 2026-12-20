using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Queries.GetCampaignStatistics;

/// <summary>
/// The campaign statistics query. It carries nothing, and that is the contract: statistics describe the module's
/// whole set, so there is no filter, no page and no sort — every caller gets the same answer.
/// <para>
/// A filtered statistic has no single honest meaning. Narrowing by the axis a breakdown partitions by collapses
/// it to one bucket, which is the information the caller wanted; narrowing by anything else leaves each breakdown
/// answering a different question from the one the header appears to ask. Refusing all of them keeps the response
/// reproducible and cacheable, keeps <c>sum(byStatus) == total</c> unconditional, and lets the future overview
/// endpoint — which has no current filter to pass down — compose this unchanged.
/// </para>
/// </summary>
public sealed record GetCampaignStatisticsQuery : IRequest<Result<CampaignStatisticsDto>>;
