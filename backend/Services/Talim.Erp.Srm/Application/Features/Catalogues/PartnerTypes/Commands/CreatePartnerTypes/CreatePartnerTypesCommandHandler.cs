using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Commands.CreatePartnerTypes;

/// <summary>Bulk-creates partner types with skip-existing de-duplication in a single transaction.</summary>
public sealed class CreatePartnerTypesCommandHandler(IPartnerTypeRepository repository)
    : IRequestHandler<CreatePartnerTypesCommand, Result>
{
    private readonly IPartnerTypeRepository _repository = repository;

    public async ValueTask<Result> Handle(CreatePartnerTypesCommand request, CancellationToken cancellationToken)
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

        var existing = await _repository.ListAsync(new PartnerTypesByNamesSpecification(distinctNames), cancellationToken);
        var existingNames = existing.Select(t => t.Name.ToLowerInvariant()).ToHashSet();

        var toInsert = distinctNames
            .Where(n => !existingNames.Contains(n.ToLowerInvariant()))
            .Select(n => PartnerType.Create(n))
            .ToList();

        if (toInsert.Count > 0)
        {
            await _repository.AddRangeAsync(toInsert, cancellationToken);
        }

        return Result.Success();
    }
}
