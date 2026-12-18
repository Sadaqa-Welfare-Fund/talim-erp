using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Commands.CreateDocumentTypes;

/// <summary>Bulk-creates document types with skip-existing de-duplication (by name) in one transaction.
/// When the same name appears twice in the payload, the first item's description wins.</summary>
public sealed class CreateDocumentTypesCommandHandler(IDocumentTypeRepository repository)
    : IRequestHandler<CreateDocumentTypesCommand, Result>
{
    private readonly IDocumentTypeRepository _repository = repository;

    public async ValueTask<Result> Handle(CreateDocumentTypesCommand request, CancellationToken cancellationToken)
    {
        var distinctItems = request.Items
            .Select(i => new CreateDocumentTypeInput(i.Name.Trim(), i.Description))
            .Where(i => i.Name.Length > 0)
            .GroupBy(i => i.Name.ToLowerInvariant())
            .Select(g => g.First())
            .ToList();

        if (distinctItems.Count == 0)
        {
            return Result.Success();
        }

        var existing = await _repository.ListAsync(
            new DocumentTypesByNamesSpecification(distinctItems.Select(i => i.Name)), cancellationToken);
        var existingNames = existing.Select(d => d.Name.ToLowerInvariant()).ToHashSet();

        var toInsert = distinctItems
            .Where(i => !existingNames.Contains(i.Name.ToLowerInvariant()))
            .Select(i => DocumentType.Create(i.Name, i.Description))
            .ToList();

        if (toInsert.Count > 0)
        {
            await _repository.AddRangeAsync(toInsert, cancellationToken);
        }

        return Result.Success();
    }
}
