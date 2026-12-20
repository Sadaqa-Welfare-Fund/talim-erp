using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.Specifications;

namespace Talim.Erp.Srm.Application.Features.Projects.Queries.GetProjectLifecycle;

public sealed class GetProjectLifecycleQueryHandler(
    IProjectRepository projects,
    IProjectActivityLogRepository logs,
    IActivityActorNameResolver actors)
    : IRequestHandler<GetProjectLifecycleQuery, Result<ProjectLifecycleDto>>
{
    private const string CancelledAction = "Cancelled";

    public async ValueTask<Result<ProjectLifecycleDto>> Handle(
        GetProjectLifecycleQuery request, CancellationToken cancellationToken)
    {
        var project = await projects.GetByIdAsync(request.ProjectId, cancellationToken);
        if (project is null)
        {
            return Result<ProjectLifecycleDto>.NotFound();
        }

        var rows = await logs.ListAsync(new ProjectLifecycleActivitySpecification(project.Id), cancellationToken);

        // A project cancelled before the activity log existed has no Cancelled row, but the aggregate stamps the
        // cancellation (when and by whom), so the entry is rebuilt from it rather than left out.
        var cancelledStamp = project.Status == ProjectStatus.Cancelled
            && rows.All(r => r.Action != CancelledAction)
            && project.CancelledOnUtc is { } cancelledOn
                ? (On: cancelledOn, By: project.CancelledByUserId?.ToString())
                : ((DateTimeOffset On, string? By)?)null;

        var stamps = rows.Select(r => r.CreatedBy).Append(cancelledStamp?.By);
        var names = await actors.ResolveForListAsync(stamps, cancellationToken);

        var entries = rows
            .Select(r => new ProjectLifecycleEntryDto(r.Action, r.OccurredOnUtc, names.ActorFor(r.CreatedBy)))
            .ToList();
        if (cancelledStamp is { } stamp)
        {
            entries.Add(new ProjectLifecycleEntryDto(CancelledAction, stamp.On, names.ActorFor(stamp.By)));
        }

        return Result<ProjectLifecycleDto>.Success(
            new ProjectLifecycleDto(entries, project.RejectionReason, project.CancellationReason));
    }
}
