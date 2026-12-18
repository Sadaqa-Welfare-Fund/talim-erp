using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Projects.Commands.ChangeProjectStatus;

/// <summary>
/// Changes a project's status through a single router: the target is a <c>ProjectStatus</c> name, routed to the
/// matching guarded transition on the aggregate. A <c>Reason</c> is required only when the target is Rejected;
/// Cancelled accepts an optional reason. Status is never set on create or edit — this is its only mutator.
/// </summary>
public sealed record ChangeProjectStatusCommand(Guid Id, string Status, string? Reason)
    : IRequest<Result<ProjectDto>>, ITransactional;
