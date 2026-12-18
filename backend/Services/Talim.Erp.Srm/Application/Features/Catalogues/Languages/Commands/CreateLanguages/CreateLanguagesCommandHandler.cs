using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.Languages;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Languages.Commands.CreateLanguages;

/// <summary>Bulk-creates languages with skip-existing de-duplication in a single transaction.</summary>
public sealed class CreateLanguagesCommandHandler(ILanguageRepository repository)
    : IRequestHandler<CreateLanguagesCommand, Result>
{
    private readonly ILanguageRepository _repository = repository;

    public async ValueTask<Result> Handle(CreateLanguagesCommand request, CancellationToken cancellationToken)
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

        var existing = await _repository.ListAsync(new LanguagesByNamesSpecification(distinctNames), cancellationToken);
        var existingNames = existing.Select(l => l.Name.ToLowerInvariant()).ToHashSet();

        var toInsert = distinctNames
            .Where(n => !existingNames.Contains(n.ToLowerInvariant()))
            .Select(n => Language.Create(n))
            .ToList();

        if (toInsert.Count > 0)
        {
            await _repository.AddRangeAsync(toInsert, cancellationToken);
        }

        return Result.Success();
    }
}
