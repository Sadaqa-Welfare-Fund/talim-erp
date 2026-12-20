using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Tasks.Commands.CreateTask;

/// <summary>Creates a task. No status parameter — a task is born Pending.</summary>
public sealed record CreateTaskCommand(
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
