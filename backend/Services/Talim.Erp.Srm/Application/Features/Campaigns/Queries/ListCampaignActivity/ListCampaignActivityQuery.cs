using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Queries.ListCampaignActivity;

/// <summary>A campaign's activity log, paged and newest-first.</summary>
public sealed record ListCampaignActivityQuery(
    Guid CampaignId,
    int PageNumber = 1,
    int PageSize = 20)
    : IRequest<Result<PaginationResult<CampaignActivityLogDto>>>;
