using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Commands.CreateRedFlags;

/// <summary>Bulk-creates red flags with skip-existing de-duplication in a single transaction.</summary>
public sealed class CreateRedFlagsCommandHandler(IRedFlagRepository repository)
    : IRequestHandler<CreateRedFlagsCommand, Result>
{
    private readonly IRedFlagRepository _repository = repository;

    public async ValueTask<Result> Handle(CreateRedFlagsCommand request, CancellationToken cancellationToken)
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

        var existing = await _repository.ListAsync(new RedFlagsByNamesSpecification(distinctNames), cancellationToken);
        var existingNames = existing.Select(f => f.Name.ToLowerInvariant()).ToHashSet();

        var toInsert = distinctNames
            .Where(n => !existingNames.Contains(n.ToLowerInvariant()))
            .Select(n => RedFlag.Create(n))
            .ToList();

        if (toInsert.Count > 0)
        {
            await _repository.AddRangeAsync(toInsert, cancellationToken);
        }

        return Result.Success();
    }
}
