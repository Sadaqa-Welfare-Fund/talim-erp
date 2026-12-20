using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;

namespace Talim.Erp.Srm.Application.Features.Projects.Commands.SetProjectPause;

public sealed class SetProjectPauseCommandHandler(
    IProjectRepository repository, IProjectCatalogueNameResolver names,
    ICurrentUserContext currentUser, TimeProvider timeProvider)
    : IRequestHandler<SetProjectPauseCommand, Result<ProjectDto>>
{
    public async ValueTask<Result<ProjectDto>> Handle(SetProjectPauseCommand request, CancellationToken ct)
    {
        // With its tags: the full response this answers with names them.
        var project = await repository.GetWithTagsAsync(request.Id, ct);
        if (project is null)
        {
            return Result<ProjectDto>.NotFound();
        }

        var nowUtc = timeProvider.GetUtcNow();
        if (request.IsPaused)
        {
            project.Pause(request.Reason, currentUser.LocalUserId, nowUtc);
        }
        else
        {
            project.Resume(nowUtc);
        }

        await repository.UpdateAsync(project, ct);
        var catalogueNames = await names.ResolveAsync(project, ct);
        return Result<ProjectDto>.Success(ProjectMappers.ToDto(project, catalogueNames, nowUtc));
    }
}
