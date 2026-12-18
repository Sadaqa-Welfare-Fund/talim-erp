using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Tasks.Mappers;

namespace Talim.Erp.Srm.Application.Features.Tasks.Queries.GetTask;

public sealed class GetTaskQueryHandler(
    ITaskRepository repository, ITaskCatalogueNameResolver names, TimeProvider timeProvider)
    : IRequestHandler<GetTaskQuery, Result<TaskDto>>
{
    public async ValueTask<Result<TaskDto>> Handle(GetTaskQuery request, CancellationToken ct)
    {
        var task = await repository.GetWithTagsAsync(request.Id, ct);
        if (task is null)
        {
            return Result<TaskDto>.NotFound();
        }

        var referenceNames = await names.ResolveAsync(task, ct);
        return Result<TaskDto>.Success(TaskMappers.ToDto(task, referenceNames, timeProvider.GetUtcNow()));
    }
}
