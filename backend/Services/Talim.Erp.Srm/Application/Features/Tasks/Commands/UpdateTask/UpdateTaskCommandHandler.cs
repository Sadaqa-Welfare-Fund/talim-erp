using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Tasks.Mappers;
using Talim.Erp.Srm.Domain.Tasks.Enums;

namespace Talim.Erp.Srm.Application.Features.Tasks.Commands.UpdateTask;

/// <summary>
/// Loads the task <em>with its tags</em>, verifies every reference the payload names, and replaces the editable
/// data in full. The status is never touched here — a task's progress moves only through its own guarded
/// transitions, which is the same split Partner and Project follow.
/// </summary>
public sealed class UpdateTaskCommandHandler(
    ITaskRepository repository,
    ITaskTypeRepository taskTypes,
    ITagRepository tags,
    IUserDirectory users,
    IPartnerRepository partners,
    ICampaignRepository campaigns,
    IProjectRepository projects,
    IContactRepository contacts,
    ITaskCatalogueNameResolver names,
    TimeProvider timeProvider,
    IAggregateChangeProbe changes) : IRequestHandler<UpdateTaskCommand, Result<TaskDto>>
{
    public async ValueTask<Result<TaskDto>> Handle(UpdateTaskCommand request, CancellationToken ct)
    {
        // GetWithTagsAsync, not GetByIdAsync: the latter loads the root alone, and SetTags below would then
        // clear against an empty collection and silently erase the task's tags.
        var task = await repository.GetWithTagsAsync(request.Id, ct);
        if (task is null)
        {
            return Result<TaskDto>.NotFound();
        }

        if (!await taskTypes.ExistsAsync(request.TaskTypeId!.Value, ct))
        {
            return Invalid(nameof(request.TaskTypeId), "The task type id does not exist.");
        }

        // Only a new or changed assignee must be active. Keeping one who was deactivated or deleted since is allowed,
        // so the rest of the task stays editable without forcing a reassignment.
        if (request.AssigneeUserId!.Value != task.AssigneeUserId
            && !await users.IsActiveUserAsync(request.AssigneeUserId!.Value, ct))
        {
            return Invalid(nameof(request.AssigneeUserId), "The assignee user id does not name an active user.");
        }

        var ownerError = await VerifyOwnerAsync(request, ct);
        if (ownerError is not null)
        {
            return ownerError;
        }

        if (await TagAssignment.VerifyAsync(tags, request.TagIds, held: task.TagIds, ct) is { } tagError)
        {
            return Result<TaskDto>.Invalid(tagError);
        }

        // Blank is absent, not invalid: the validator's membership rule is skipped for a blank value, so
        // defaulting on null alone would hand `""` to FromName and turn a cleared field into a 500.
        var priority = string.IsNullOrWhiteSpace(request.Priority)
            ? TaskItemPriority.Medium
            : SmartEnum<TaskItemPriority>.FromName(request.Priority, ignoreCase: true);

        task.Update(
            request.Title, request.Description, request.DueAt, priority,
            request.TaskTypeId!.Value, request.AssigneeUserId!.Value, timeProvider.GetUtcNow(),
            request.PartnerId, request.CampaignId, request.ProjectId, request.ContactId);
        task.SetTags(request.TagIds);

        // After the mutation, before the write is staged — separate from Update because the detected field
        // names do not exist until it has run. RecordUpdated drops AssigneeUserId from what it is handed:
        // Update raises TaskReassignedDomainEvent itself, so a reassignment alone must not produce a second
        // line.
        task.RecordUpdated(timeProvider.GetUtcNow(), changes.ModifiedPropertyNames(task));

        await repository.UpdateAsync(task, ct);

        var referenceNames = await names.ResolveAsync(task, ct);
        return Result<TaskDto>.Success(TaskMappers.ToDto(task, referenceNames, timeProvider.GetUtcNow()));
    }

    /// <summary>Exactly one owner is set — the validator guarantees it — so exactly one of these runs.</summary>
    private async Task<Result<TaskDto>?> VerifyOwnerAsync(UpdateTaskCommand request, CancellationToken ct)
    {
        if (request.PartnerId is { } partnerId && !await partners.ExistsAsync(partnerId, ct))
        {
            return Invalid(nameof(request.PartnerId), "The partner id does not exist.");
        }

        if (request.CampaignId is { } campaignId && (await campaigns.ListByIdsAsync([campaignId], ct)).Count == 0)
        {
            return Invalid(nameof(request.CampaignId), "The campaign id does not exist.");
        }

        if (request.ProjectId is { } projectId && (await projects.ListByIdsAsync([projectId], ct)).Count == 0)
        {
            return Invalid(nameof(request.ProjectId), "The project id does not exist.");
        }

        if (request.ContactId is { } contactId && (await contacts.ListByIdsAsync([contactId], ct)).Count == 0)
        {
            return Invalid(nameof(request.ContactId), "The contact id does not exist.");
        }

        return null;
    }

    private static Result<TaskDto> Invalid(string identifier, string message) =>
        Result<TaskDto>.Invalid(new ValidationError { Identifier = identifier, ErrorMessage = message });
}
