using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Partners.Queries.ListPartnerActivity;

/// <summary>A partner's activity log, paged and newest-first.</summary>
public sealed record ListPartnerActivityQuery(
    Guid PartnerId,
    int PageNumber = 1,
    int PageSize = 20)
    : IRequest<Result<PaginationResult<PartnerActivityLogDto>>>;
