using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Tasks.Commands.UpdateTask;

/// <summary>Full-replace edit of a task's editable data. No status and no blocked state: those move only
/// through their own endpoints.</summary>
public sealed record UpdateTaskCommand(
    Guid Id,
    string Title,
    DateTimeOffset DueAt,
    Guid? TaskTypeId,
    Guid? AssigneeUserId,
    string? Priority = null,
    string? Description = null,
    Guid? PartnerId = null,
    Guid? CampaignId = null,
    Guid? ProjectId = null,
    Guid? ContactId = null,
    IReadOnlyList<Guid>? TagIds = null) : IRequest<Result<TaskDto>>, ITransactional;
