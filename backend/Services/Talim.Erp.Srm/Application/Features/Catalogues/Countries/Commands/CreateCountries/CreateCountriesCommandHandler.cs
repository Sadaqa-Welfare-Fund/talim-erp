using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Countries.Commands.CreateCountries;

/// <summary>Bulk-creates countries: skip-existing by name, reject a code that collides with an existing
/// (different) country, all in one transaction.</summary>
public sealed class CreateCountriesCommandHandler(ICountryRepository repository)
    : IRequestHandler<CreateCountriesCommand, Result>
{
    private readonly ICountryRepository _repository = repository;

    public async ValueTask<Result> Handle(CreateCountriesCommand request, CancellationToken cancellationToken)
    {
        var distinct = request.Countries
            .Where(t => !string.IsNullOrWhiteSpace(t.Name) && !string.IsNullOrWhiteSpace(t.Code))
            .GroupBy(t => t.Name.Trim().ToLowerInvariant())
            .Select(g => g.First())
            .ToList();

        if (distinct.Count == 0)
        {
            return Result.Success();
        }

        // In-request code collision.
        var dupCode = distinct.GroupBy(t => t.Code.Trim().ToUpperInvariant()).FirstOrDefault(g => g.Count() > 1);
        if (dupCode is not null)
        {
            return Result.Invalid(new ValidationError
            {
                Identifier = "Code",
                ErrorMessage = $"Code '{dupCode.Key}' is used by more than one country in the request.",
            });
        }

        var existingByName = await _repository.ListAsync(
            new CountriesByNamesSpecification(distinct.Select(t => t.Name)), cancellationToken);
        var existingNames = existingByName.Select(t => t.Name.ToLowerInvariant()).ToHashSet();

        var toInsert = distinct.Where(t => !existingNames.Contains(t.Name.Trim().ToLowerInvariant())).ToList();
        if (toInsert.Count == 0)
        {
            return Result.Success();
        }

        // A code already owned by a (different) existing country is a conflict, not a skip.
        var codeOwners = await _repository.ListAsync(
            new CountriesByCodesSpecification(toInsert.Select(t => t.Code)), cancellationToken);
        if (codeOwners.Count > 0)
        {
            return Result.Invalid(new ValidationError
            {
                Identifier = "Code",
                ErrorMessage = $"Code '{codeOwners[0].Code}' already belongs to another country.",
            });
        }

        await _repository.AddRangeAsync(
            toInsert.Select(t => Country.Create(t.Name, t.Code)).ToList(), cancellationToken);
        return Result.Success();
    }
}
