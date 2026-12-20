using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Cities.Commands.CreateCities;

/// <summary>
/// Bulk-creates cities under one country with skip-existing de-duplication, in a single transaction. "Does
/// this country exist?" is a Countries rule, so it is asked through that aggregate's own repository rather
/// than reimplemented here.
/// </summary>
public sealed class CreateCitiesCommandHandler(
    ICityRepository repository,
    ICountryRepository countryRepository)
    : IRequestHandler<CreateCitiesCommand, Result>
{
    private readonly ICityRepository _repository = repository;
    private readonly ICountryRepository _countryRepository = countryRepository;

    public async ValueTask<Result> Handle(CreateCitiesCommand request, CancellationToken cancellationToken)
    {
        // Stateful, so it belongs here rather than in the validator. Invalid rather than NotFound: the country
        // is an input to a create, not the resource being addressed, and the caller fixes it by sending a
        // different id.
        if (!await _countryRepository.AllExistAsync([request.CountryId], cancellationToken))
        {
            return Result.Invalid(new ValidationError
            {
                Identifier = nameof(request.CountryId),
                ErrorMessage = $"Country '{request.CountryId}' does not exist.",
            });
        }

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

        // Scoped to this country: a name already taken under a different country is not a collision.
        var existing = await _repository.ListAsync(
            new CitiesByNamesSpecification(request.CountryId, distinctNames), cancellationToken);
        var existingNames = existing.Select(c => c.Name.ToLowerInvariant()).ToHashSet();

        var toInsert = distinctNames
            .Where(n => !existingNames.Contains(n.ToLowerInvariant()))
            .Select(n => City.Create(request.CountryId, n))
            .ToList();

        if (toInsert.Count > 0)
        {
            await _repository.AddRangeAsync(toInsert, cancellationToken);
        }

        return Result.Success();
    }
}
