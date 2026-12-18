using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Contacts.Queries.ListContactActivity;

/// <summary>A contact's activity log, paged and newest-first.</summary>
public sealed record ListContactActivityQuery(
    Guid ContactId,
    int PageNumber = 1,
    int PageSize = 20)
    : IRequest<Result<PaginationResult<ContactActivityLogDto>>>;
