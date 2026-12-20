using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;

namespace Talim.Erp.Srm.Application.Features.Projects.Commands.SetProjectTags;

/// <summary>
/// Loads the project, verifies the new tag set under rule A (held = the tags it carries, so a retired tag it already
/// has survives), replaces the set and records the change. The response carries the whole project with its
/// references — the SRM write convention.
/// </summary>
public sealed class SetProjectTagsCommandHandler(
    IProjectRepository repository,
    IProjectCatalogueNameResolver names,
    ITagRepository tags,
    TimeProvider timeProvider,
    IAggregateChangeProbe changes)
    : IRequestHandler<SetProjectTagsCommand, Result<ProjectDto>>
{
    public async ValueTask<Result<ProjectDto>> Handle(
        SetProjectTagsCommand request, CancellationToken cancellationToken)
    {
        // GetWithTagsAsync: SetTags diffs against the loaded links, so a project loaded without them would re-insert every
        // held tag and fail rule A on a retired one it already carries.
        var project = await repository.GetWithTagsAsync(request.Id, cancellationToken);
        if (project is null)
        {
            return Result<ProjectDto>.NotFound();
        }

        if (await TagAssignment.VerifyAsync(tags, request.TagIds, held: project.TagIds, cancellationToken) is { } tagError)
        {
            return Result<ProjectDto>.Invalid(tagError);
        }

        project.SetTags(request.TagIds);
        project.RecordUpdated(timeProvider.GetUtcNow(), changes.ModifiedPropertyNames(project));

        await repository.UpdateAsync(project, cancellationToken);

        var catalogueNames = await names.ResolveAsync(project, cancellationToken);

        return Result<ProjectDto>.Success(ProjectMappers.ToDto(project, catalogueNames, timeProvider.GetUtcNow()));
    }
}
