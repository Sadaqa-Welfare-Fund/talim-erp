using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Projects.Commands.SetProjectPause;

/// <summary>Flips a project's pause flag (health axis). <c>IsPaused = true</c> pauses with an optional reason;
/// <c>false</c> resumes (any reason is ignored). The actor comes from the current-user context. Pause is legal
/// only from a live phase (Proposal/Planned/InProgress) — enforced by the aggregate.</summary>
public sealed record SetProjectPauseCommand(Guid Id, bool IsPaused, string? Reason)
    : IRequest<Result<ProjectDto>>, ITransactional;
