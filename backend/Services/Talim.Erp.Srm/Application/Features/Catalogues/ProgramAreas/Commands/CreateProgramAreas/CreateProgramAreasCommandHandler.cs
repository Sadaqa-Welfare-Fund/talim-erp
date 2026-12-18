using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Commands.CreateProgramAreas;

/// <summary>Bulk-creates program areas with skip-existing de-duplication (by name) in one transaction.
/// When the same name appears twice in the payload, the first item's description wins.</summary>
public sealed class CreateProgramAreasCommandHandler(IProgramAreaRepository repository)
    : IRequestHandler<CreateProgramAreasCommand, Result>
{
    private readonly IProgramAreaRepository _repository = repository;

    public async ValueTask<Result> Handle(CreateProgramAreasCommand request, CancellationToken cancellationToken)
    {
        var distinctItems = request.Items
            .Select(i => new CreateProgramAreaInput(i.Name.Trim(), i.Description))
            .Where(i => i.Name.Length > 0)
            .GroupBy(i => i.Name.ToLowerInvariant())
            .Select(g => g.First())
            .ToList();

        if (distinctItems.Count == 0)
        {
            return Result.Success();
        }

        var existing = await _repository.ListAsync(
            new ProgramAreasByNamesSpecification(distinctItems.Select(i => i.Name)), cancellationToken);
        var existingNames = existing.Select(p => p.Name.ToLowerInvariant()).ToHashSet();

        var toInsert = distinctItems
            .Where(i => !existingNames.Contains(i.Name.ToLowerInvariant()))
            .Select(i => ProgramArea.Create(i.Name, i.Description))
            .ToList();

        if (toInsert.Count > 0)
        {
            await _repository.AddRangeAsync(toInsert, cancellationToken);
        }

        return Result.Success();
    }
}
