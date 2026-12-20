using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Projects.Queries.ListProjectActivity;

/// <summary>A project's activity log, paged and newest-first.</summary>
public sealed record ListProjectActivityQuery(
    Guid ProjectId,
    int PageNumber = 1,
    int PageSize = 20)
    : IRequest<Result<PaginationResult<ProjectActivityLogDto>>>;
