using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Commands.CreateProjectTypes;

/// <summary>Bulk-creates project types with skip-existing de-duplication in a single transaction.</summary>
public sealed class CreateProjectTypesCommandHandler(IProjectTypeRepository repository)
    : IRequestHandler<CreateProjectTypesCommand, Result>
{
    private readonly IProjectTypeRepository _repository = repository;

    public async ValueTask<Result> Handle(CreateProjectTypesCommand request, CancellationToken cancellationToken)
    {
        var distinctNames = request.Names
            .Select(n => n.Trim())
            .Where(n => n.Length > 0)
            .GroupBy(n => n.ToLowerInvariant())
            .Select(g => g.First())
            .ToList();

        if (distinctNames.Count == 0)
        {
            return Result.Success();
        }

        var existing = await _repository.ListAsync(new ProjectTypesByNamesSpecification(distinctNames), cancellationToken);
        var existingNames = existing.Select(t => t.Name.ToLowerInvariant()).ToHashSet();

        var toInsert = distinctNames
            .Where(n => !existingNames.Contains(n.ToLowerInvariant()))
            .Select(n => ProjectType.Create(n))
            .ToList();

        if (toInsert.Count > 0)
        {
            await _repository.AddRangeAsync(toInsert, cancellationToken);
        }

        return Result.Success();
    }
}
