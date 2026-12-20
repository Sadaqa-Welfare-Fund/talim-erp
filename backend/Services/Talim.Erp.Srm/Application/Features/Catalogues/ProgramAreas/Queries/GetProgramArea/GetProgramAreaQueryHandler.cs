using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Mappers;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Queries.GetProgramArea;

public sealed class GetProgramAreaQueryHandler(IProgramAreaRepository repository)
    : IRequestHandler<GetProgramAreaQuery, Result<ProgramAreaDto>>
{
    private readonly IProgramAreaRepository _repository = repository;

    public async ValueTask<Result<ProgramAreaDto>> Handle(GetProgramAreaQuery request, CancellationToken cancellationToken)
    {
        var programArea = await _repository.GetByIdAsync(request.Id, cancellationToken);

        return programArea is null
            ? Result<ProgramAreaDto>.NotFound()
            : Result<ProgramAreaDto>.Success(ProgramAreaMappers.ToDto(programArea));
    }
}
