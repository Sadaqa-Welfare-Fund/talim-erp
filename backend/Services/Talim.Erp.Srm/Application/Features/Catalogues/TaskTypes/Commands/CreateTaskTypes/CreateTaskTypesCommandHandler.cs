using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.TaskTypes.Commands.CreateTaskTypes;

/// <summary>Bulk-creates task types with skip-existing de-duplication in a single transaction.</summary>
public sealed class CreateTaskTypesCommandHandler(ITaskTypeRepository repository)
    : IRequestHandler<CreateTaskTypesCommand, Result>
{
    private readonly ITaskTypeRepository _repository = repository;

    public async ValueTask<Result> Handle(CreateTaskTypesCommand request, CancellationToken cancellationToken)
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

        var existing = await _repository.ListAsync(new TaskTypesByNamesSpecification(distinctNames), cancellationToken);
        var existingNames = existing.Select(t => t.Name.ToLowerInvariant()).ToHashSet();

        var toInsert = distinctNames
            .Where(n => !existingNames.Contains(n.ToLowerInvariant()))
            .Select(n => TaskType.Create(n))
            .ToList();

        if (toInsert.Count > 0)
        {
            await _repository.AddRangeAsync(toInsert, cancellationToken);
        }

        return Result.Success();
    }
}
