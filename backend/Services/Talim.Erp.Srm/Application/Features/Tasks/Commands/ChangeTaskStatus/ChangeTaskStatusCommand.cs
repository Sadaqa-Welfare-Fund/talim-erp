using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Tasks.Commands.ChangeTaskStatus;

/// <summary>Names the target status; the handler routes it to the matching guarded transition. The actor is
/// never in the payload — it comes from the request context.</summary>
public sealed record ChangeTaskStatusCommand(Guid Id, string Status, string? Reason = null)
    : IRequest<Result<TaskDto>>, ITransactional;
