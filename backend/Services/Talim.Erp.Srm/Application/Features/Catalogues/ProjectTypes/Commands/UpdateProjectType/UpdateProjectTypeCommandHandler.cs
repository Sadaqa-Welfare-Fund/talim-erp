using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Commands.UpdateProjectType;

/// <summary>Loads the project type, full-replaces its editable fields and persists. NotFound on unknown id,
/// Invalid on a name collision with a different project type.</summary>
public sealed class UpdateProjectTypeCommandHandler(IProjectTypeRepository repository)
    : IRequestHandler<UpdateProjectTypeCommand, Result<ProjectTypeDto>>
{
    private readonly IProjectTypeRepository _repository = repository;

    public async ValueTask<Result<ProjectTypeDto>> Handle(UpdateProjectTypeCommand request, CancellationToken cancellationToken)
    {
        var projectType = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (projectType is null)
        {
            return Result<ProjectTypeDto>.NotFound();
        }

        var existing = await _repository.FirstOrDefaultAsync(
            new ProjectTypeByNameSpecification(request.Name), cancellationToken);
        if (existing is not null && existing.Id != projectType.Id)
        {
            return Result<ProjectTypeDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = $"A project type named '{request.Name.Trim()}' already exists.",
            });
        }

        projectType.Update(request.Name, request.IsActive);
        await _repository.UpdateAsync(projectType, cancellationToken);

        return Result<ProjectTypeDto>.Success(ProjectTypeMappers.ToDto(projectType));
    }
}
