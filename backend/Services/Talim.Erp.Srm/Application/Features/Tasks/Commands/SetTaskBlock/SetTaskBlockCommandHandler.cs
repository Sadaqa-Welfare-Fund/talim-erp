using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Tasks.Mappers;

namespace Talim.Erp.Srm.Application.Features.Tasks.Commands.SetTaskBlock;

/// <summary>Routes the flag to the aggregate's block or unblock. Both are idempotent, so a retried request is
/// a success that changes nothing and announces nothing.</summary>
public sealed class SetTaskBlockCommandHandler(
    ITaskRepository repository, ITaskCatalogueNameResolver names,
    ICurrentUserContext currentUser, TimeProvider timeProvider)
    : IRequestHandler<SetTaskBlockCommand, Result<TaskDto>>
{
    public async ValueTask<Result<TaskDto>> Handle(SetTaskBlockCommand request, CancellationToken ct)
    {
        var task = await repository.GetWithTagsAsync(request.Id, ct);
        if (task is null)
        {
            return Result<TaskDto>.NotFound();
        }

        var nowUtc = timeProvider.GetUtcNow();
        if (request.IsBlocked)
        {
            task.Block(request.Reason, currentUser.LocalUserId, nowUtc);
        }
        else
        {
            task.Unblock(nowUtc);
        }

        await repository.UpdateAsync(task, ct);
        var referenceNames = await names.ResolveAsync(task, ct);
        return Result<TaskDto>.Success(TaskMappers.ToDto(task, referenceNames, nowUtc));
    }
}
