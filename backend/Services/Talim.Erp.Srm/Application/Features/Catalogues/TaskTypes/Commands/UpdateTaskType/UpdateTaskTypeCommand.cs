using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.TaskTypes.Commands.UpdateTaskType;

public sealed record UpdateTaskTypeCommand(Guid Id, string Name, bool IsActive)
    : IRequest<Result<TaskTypeDto>>, ITransactional;
