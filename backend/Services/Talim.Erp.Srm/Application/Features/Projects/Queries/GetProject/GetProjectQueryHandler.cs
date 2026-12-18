using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;

namespace Talim.Erp.Srm.Application.Features.Projects.Queries.GetProject;

public sealed class GetProjectQueryHandler(
    IProjectRepository repository, IProjectCatalogueNameResolver names, TimeProvider timeProvider)
    : IRequestHandler<GetProjectQuery, Result<ProjectDto>>
{
    public async ValueTask<Result<ProjectDto>> Handle(GetProjectQuery request, CancellationToken ct)
    {
        // With its tags: the full response this answers with names them.
        var project = await repository.GetWithTagsAsync(request.Id, ct);
        if (project is null)
        {
            return Result<ProjectDto>.NotFound();
        }
        var catalogueNames = await names.ResolveAsync(project, ct);
        return Result<ProjectDto>.Success(ProjectMappers.ToDto(project, catalogueNames, timeProvider.GetUtcNow()));
    }
}
