using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Tasks.Mappers;
using Talim.Erp.Srm.Domain.Tasks.Enums;

namespace Talim.Erp.Srm.Application.Features.Tasks.Commands.ChangeTaskStatus;

/// <summary>
/// Loads the task, maps the target <c>TaskItemStatus</c> to the matching guarded transition, and persists. The
/// validator guarantees a known status name; the aggregate's guards enforce transition legality (an illegal
/// move throws a business-rule violation mapped to a 400 by the pipeline). Pending is not a reachable target —
/// a task is born Pending and never returns.
/// </summary>
public sealed class ChangeTaskStatusCommandHandler(
    ITaskRepository repository, ITaskCatalogueNameResolver names,
    ICurrentUserContext currentUser, TimeProvider timeProvider)
    : IRequestHandler<ChangeTaskStatusCommand, Result<TaskDto>>
{
    public async ValueTask<Result<TaskDto>> Handle(ChangeTaskStatusCommand request, CancellationToken ct)
    {
        var task = await repository.GetWithTagsAsync(request.Id, ct);
        if (task is null)
        {
            return Result<TaskDto>.NotFound();
        }

        var target = SmartEnum<TaskItemStatus>.FromName(request.Status, ignoreCase: true);
        var actor = currentUser.LocalUserId;
        var nowUtc = timeProvider.GetUtcNow();

        // Route the target status to the aggregate's guarded transition. The method names stay action-based; the
        // resulting states are the app-vocabulary values.
        if (target == TaskItemStatus.InProgress)
        {
            task.Start(nowUtc);
        }
        else if (target == TaskItemStatus.Completed)
        {
            task.Complete(nowUtc);
        }
        else if (target == TaskItemStatus.Cancelled)
        {
            task.Cancel(actor, request.Reason, nowUtc);
        }
        else
        {
            // Pending (or any non-reachable target): not a legal destination.
            return Result<TaskDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.Status),
                ErrorMessage = $"Cannot transition a task to {target.Name}.",
            });
        }

        await repository.UpdateAsync(task, ct);
        var referenceNames = await names.ResolveAsync(task, ct);
        return Result<TaskDto>.Success(TaskMappers.ToDto(task, referenceNames, nowUtc));
    }
}
