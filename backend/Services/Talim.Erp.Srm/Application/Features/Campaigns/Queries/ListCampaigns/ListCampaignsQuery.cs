using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Queries.ListCampaigns;

/// <summary>
/// The campaign list query. <c>CampaignTypeIds</c> combines by membership (OR): a campaign has exactly one
/// type, so ANDing two type ids is unsatisfiable and would empty every multi-value page. <c>From</c>/<c>To</c>
/// match by period overlap, each bound independent. <c>IncludeArchived</c> defaults false, so archived
/// campaigns are hidden unless the caller opts in. <c>TagIds</c> narrows (AND): a campaign carries many tags,
/// so each one named must be carried.
/// </summary>
public sealed record ListCampaignsQuery(
    int PageNumber = 1,
    int PageSize = 20,
    string? Search = null,
    string? Status = null,
    IReadOnlyList<Guid>? CampaignTypeIds = null,
    DateOnly? From = null,
    DateOnly? To = null,
    bool IncludeArchived = false,
    IReadOnlyList<Guid>? TagIds = null)
    : IRequest<Result<PaginationResult<CampaignListItemDto>>>;
