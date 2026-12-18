using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Commands.UpdateProgramArea;

/// <summary>Loads the program area, full-replaces its editable fields and persists. NotFound on unknown id,
/// Invalid on a name collision with a different program area.</summary>
public sealed class UpdateProgramAreaCommandHandler(IProgramAreaRepository repository)
    : IRequestHandler<UpdateProgramAreaCommand, Result<ProgramAreaDto>>
{
    private readonly IProgramAreaRepository _repository = repository;

    public async ValueTask<Result<ProgramAreaDto>> Handle(UpdateProgramAreaCommand request, CancellationToken cancellationToken)
    {
        var programArea = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (programArea is null)
        {
            return Result<ProgramAreaDto>.NotFound();
        }

        var existing = await _repository.FirstOrDefaultAsync(
            new ProgramAreaByNameSpecification(request.Name), cancellationToken);
        if (existing is not null && existing.Id != programArea.Id)
        {
            return Result<ProgramAreaDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = $"A program area named '{request.Name.Trim()}' already exists.",
            });
        }

        programArea.Update(request.Name, request.Description, request.IsActive);
        await _repository.UpdateAsync(programArea, cancellationToken);

        return Result<ProgramAreaDto>.Success(ProgramAreaMappers.ToDto(programArea));
    }
}
