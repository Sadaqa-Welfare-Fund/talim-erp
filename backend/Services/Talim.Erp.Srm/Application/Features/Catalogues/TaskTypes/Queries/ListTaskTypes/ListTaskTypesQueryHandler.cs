using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.TaskTypes.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.TaskTypes.Queries.ListTaskTypes;

public sealed class ListTaskTypesQueryHandler(ITaskTypeRepository repository)
    : IRequestHandler<ListTaskTypesQuery, Result<IReadOnlyCollection<TaskTypeDto>>>
{
    private readonly ITaskTypeRepository _repository = repository;

    public async ValueTask<Result<IReadOnlyCollection<TaskTypeDto>>> Handle(
        ListTaskTypesQuery request, CancellationToken cancellationToken)
    {
        var taskTypes = await _repository.ListAsync(
            new TaskTypesListSpecification(request.ActiveOnly), cancellationToken);

        IReadOnlyCollection<TaskTypeDto> items = taskTypes.Select(TaskTypeMappers.ToDto).ToList();

        return Result<IReadOnlyCollection<TaskTypeDto>>.Success(items);
    }
}
