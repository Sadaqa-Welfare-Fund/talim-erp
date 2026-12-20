using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.TaskTypes.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.TaskTypes.Commands.UpdateTaskType;

/// <summary>Loads the task type, full-replaces its editable fields and persists. NotFound on unknown id,
/// Invalid on a name collision with a different task type.</summary>
public sealed class UpdateTaskTypeCommandHandler(ITaskTypeRepository repository)
    : IRequestHandler<UpdateTaskTypeCommand, Result<TaskTypeDto>>
{
    private readonly ITaskTypeRepository _repository = repository;

    public async ValueTask<Result<TaskTypeDto>> Handle(UpdateTaskTypeCommand request, CancellationToken cancellationToken)
    {
        var taskType = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (taskType is null)
        {
            return Result<TaskTypeDto>.NotFound();
        }

        var existing = await _repository.FirstOrDefaultAsync(
            new TaskTypeByNameSpecification(request.Name), cancellationToken);
        if (existing is not null && existing.Id != taskType.Id)
        {
            return Result<TaskTypeDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = $"A task type named '{request.Name.Trim()}' already exists.",
            });
        }

        taskType.Update(request.Name, request.IsActive);
        await _repository.UpdateAsync(taskType, cancellationToken);

        return Result<TaskTypeDto>.Success(TaskTypeMappers.ToDto(taskType));
    }
}
