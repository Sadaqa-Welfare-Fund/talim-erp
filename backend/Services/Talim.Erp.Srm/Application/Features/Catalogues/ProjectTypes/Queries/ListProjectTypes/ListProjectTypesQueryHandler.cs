using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Queries.ListProjectTypes;

public sealed class ListProjectTypesQueryHandler(IProjectTypeRepository repository)
    : IRequestHandler<ListProjectTypesQuery, Result<IReadOnlyCollection<ProjectTypeDto>>>
{
    private readonly IProjectTypeRepository _repository = repository;

    public async ValueTask<Result<IReadOnlyCollection<ProjectTypeDto>>> Handle(
        ListProjectTypesQuery request, CancellationToken cancellationToken)
    {
        var projectTypes = await _repository.ListAsync(
            new ProjectTypesListSpecification(request.ActiveOnly), cancellationToken);

        IReadOnlyCollection<ProjectTypeDto> items = projectTypes.Select(ProjectTypeMappers.ToDto).ToList();

        return Result<IReadOnlyCollection<ProjectTypeDto>>.Success(items);
    }
}
