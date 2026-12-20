using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Tasks.Mappers;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;

namespace Talim.Erp.Srm.Application.Features.Tasks.Commands.CreateTask;

/// <summary>
/// Verifies every reference the payload names, then builds the task. Each check is a question owned by another
/// aggregate and asked through that aggregate's bespoke repository; the assignee is asked through the
/// cross-module <see cref="IUserDirectory"/> seam, because it names a user in Identity rather than a row this
/// module can reach. The validator has already ruled on shape and on the exactly-one-owner rule — everything
/// here needs a query, which is what keeps it out of the validator.
/// </summary>
public sealed class CreateTaskCommandHandler(
    ITaskRepository repository,
    ITaskTypeRepository taskTypes,
    ITagRepository tags,
    IUserDirectory users,
    IPartnerRepository partners,
    ICampaignRepository campaigns,
    IProjectRepository projects,
    IContactRepository contacts,
    ITaskCatalogueNameResolver names,
    TimeProvider timeProvider) : IRequestHandler<CreateTaskCommand, Result<TaskDto>>
{
    public async ValueTask<Result<TaskDto>> Handle(CreateTaskCommand request, CancellationToken ct)
    {
        if (!await taskTypes.ExistsAsync(request.TaskTypeId!.Value, ct))
        {
            return Invalid(nameof(request.TaskTypeId), "The task type id does not exist.");
        }

        if (!await users.IsActiveUserAsync(request.AssigneeUserId!.Value, ct))
        {
            return Invalid(nameof(request.AssigneeUserId), "The assignee user id does not name an active user.");
        }

        var ownerError = await VerifyOwnerAsync(request, ct);
        if (ownerError is not null)
        {
            return ownerError;
        }

        if (await TagAssignment.VerifyAsync(tags, request.TagIds, held: [], ct) is { } tagError)
        {
            return Result<TaskDto>.Invalid(tagError);
        }

        // Blank is absent, not invalid: the validator's membership rule is skipped for a blank value, so
        // defaulting on null alone would hand `""` to FromName and turn a cleared field into a 500.
        var priority = string.IsNullOrWhiteSpace(request.Priority)
            ? TaskItemPriority.Medium
            : SmartEnum<TaskItemPriority>.FromName(request.Priority, ignoreCase: true);

        // One clock reading: the creation event carries it, and the response's overdue flag is computed from
        // the same instant, so a task cannot be created and immediately reported against a different now.
        var nowUtc = timeProvider.GetUtcNow();

        var task = TaskItem.Create(
            request.Title, request.DueAt, nowUtc, request.TaskTypeId!.Value, request.AssigneeUserId!.Value,
            priority, request.Description,
            request.PartnerId, request.CampaignId, request.ProjectId, request.ContactId);
        task.SetTags(request.TagIds);

        await repository.AddAsync(task, ct);

        var referenceNames = await names.ResolveAsync(task, ct);
        return Result<TaskDto>.Success(TaskMappers.ToDto(task, referenceNames, nowUtc));
    }

    /// <summary>Exactly one owner is set — the validator guarantees it — so exactly one of these runs.</summary>
    private async Task<Result<TaskDto>?> VerifyOwnerAsync(CreateTaskCommand request, CancellationToken ct)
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
