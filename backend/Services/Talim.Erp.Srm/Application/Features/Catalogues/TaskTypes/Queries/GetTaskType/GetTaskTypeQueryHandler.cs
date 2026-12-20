using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.TaskTypes.Mappers;

namespace Talim.Erp.Srm.Application.Features.Catalogues.TaskTypes.Queries.GetTaskType;

public sealed class GetTaskTypeQueryHandler(ITaskTypeRepository repository)
    : IRequestHandler<GetTaskTypeQuery, Result<TaskTypeDto>>
{
    private readonly ITaskTypeRepository _repository = repository;

    public async ValueTask<Result<TaskTypeDto>> Handle(GetTaskTypeQuery request, CancellationToken cancellationToken)
    {
        var taskType = await _repository.GetByIdAsync(request.Id, cancellationToken);

        return taskType is null
            ? Result<TaskTypeDto>.NotFound()
            : Result<TaskTypeDto>.Success(TaskTypeMappers.ToDto(taskType));
    }
}
