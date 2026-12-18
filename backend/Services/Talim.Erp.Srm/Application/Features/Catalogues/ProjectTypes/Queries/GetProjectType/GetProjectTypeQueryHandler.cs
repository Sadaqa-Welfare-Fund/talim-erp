using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Mappers;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Queries.GetProjectType;

public sealed class GetProjectTypeQueryHandler(IProjectTypeRepository repository)
    : IRequestHandler<GetProjectTypeQuery, Result<ProjectTypeDto>>
{
    private readonly IProjectTypeRepository _repository = repository;

    public async ValueTask<Result<ProjectTypeDto>> Handle(GetProjectTypeQuery request, CancellationToken cancellationToken)
    {
        var projectType = await _repository.GetByIdAsync(request.Id, cancellationToken);

        return projectType is null
            ? Result<ProjectTypeDto>.NotFound()
            : Result<ProjectTypeDto>.Success(ProjectTypeMappers.ToDto(projectType));
    }
}
