using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Tasks.Queries.ListTaskActivity;

public sealed record ListTaskActivityQuery(Guid TaskId, int PageNumber = 1, int PageSize = 20)
    : IRequest<Result<PaginationResult<TaskActivityLogDto>>>;
