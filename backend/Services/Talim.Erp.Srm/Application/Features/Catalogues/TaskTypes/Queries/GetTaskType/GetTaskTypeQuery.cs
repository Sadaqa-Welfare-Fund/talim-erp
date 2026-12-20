using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.TaskTypes.Queries.GetTaskType;

public sealed record GetTaskTypeQuery(Guid Id) : IRequest<Result<TaskTypeDto>>;
