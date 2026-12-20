using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Domain.Projects.Enums;

namespace Talim.Erp.Srm.Application.Features.Projects.Commands.ChangeProjectStatus;

/// <summary>
/// Loads the project, maps the target <c>ProjectStatus</c> to the matching guarded transition, and persists. The
/// validator guarantees a known status name (and a reason for Rejected); the aggregate's guards enforce transition
/// legality (an illegal move throws a business-rule violation mapped to a 400 by the pipeline). Draft is not a
/// reachable target — a project is born Draft and never returns.
/// </summary>
public sealed class ChangeProjectStatusCommandHandler(
    IProjectRepository repository, IProjectCatalogueNameResolver names,
    ICurrentUserContext currentUser, TimeProvider timeProvider)
    : IRequestHandler<ChangeProjectStatusCommand, Result<ProjectDto>>
{
    public async ValueTask<Result<ProjectDto>> Handle(ChangeProjectStatusCommand request, CancellationToken ct)
    {
        // With its tags: the full response this answers with names them.
        var project = await repository.GetWithTagsAsync(request.Id, ct);
        if (project is null)
        {
            return Result<ProjectDto>.NotFound();
        }

        var target = SmartEnum<ProjectStatus>.FromName(request.Status, ignoreCase: true);
        var actor = currentUser.LocalUserId;
        var nowUtc = timeProvider.GetUtcNow();

        // Route the target status to the aggregate's guarded transition. The method names stay action-based; the
        // resulting states are the app-vocabulary values.
        if (target == ProjectStatus.Proposal)
        {
            project.Submit(nowUtc);
        }
        else if (target == ProjectStatus.Planned)
        {
            project.Approve(actor, nowUtc);
        }
        else if (target == ProjectStatus.InProgress)
        {
            project.Start(nowUtc);
        }
        else if (target == ProjectStatus.Completed)
        {
            project.Complete(nowUtc);
        }
        else if (target == ProjectStatus.Rejected)
        {
            project.Reject(actor, request.Reason!, nowUtc);
        }
        else if (target == ProjectStatus.Cancelled)
        {
            project.Cancel(actor, request.Reason, nowUtc);
        }
        else
        {
            // Draft (or any non-reachable target): not a legal destination.
            return Result<ProjectDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.Status),
                ErrorMessage = $"Cannot transition a project to {target.Name}.",
            });
        }

        await repository.UpdateAsync(project, ct);
        var catalogueNames = await names.ResolveAsync(project, ct);
        return Result<ProjectDto>.Success(ProjectMappers.ToDto(project, catalogueNames, nowUtc));
    }
}
