using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Queries.ListProgramAreas;

public sealed class ListProgramAreasQueryHandler(IProgramAreaRepository repository)
    : IRequestHandler<ListProgramAreasQuery, Result<IReadOnlyCollection<ProgramAreaDto>>>
{
    private readonly IProgramAreaRepository _repository = repository;

    public async ValueTask<Result<IReadOnlyCollection<ProgramAreaDto>>> Handle(
        ListProgramAreasQuery request, CancellationToken cancellationToken)
    {
        var programAreas = await _repository.ListAsync(
            new ProgramAreasListSpecification(request.ActiveOnly), cancellationToken);

        IReadOnlyCollection<ProgramAreaDto> items = programAreas.Select(ProgramAreaMappers.ToDto).ToList();

        return Result<IReadOnlyCollection<ProgramAreaDto>>.Success(items);
    }
}
