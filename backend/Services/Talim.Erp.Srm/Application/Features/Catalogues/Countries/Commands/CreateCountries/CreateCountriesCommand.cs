using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Countries.Commands.CreateCountries;

/// <summary>One country to create — its name and 3-letter code.</summary>
public sealed record CountryInput(string Name, string Code);

/// <summary>Bulk create: skip-existing by name, de-duplicated; a code colliding with a different country is
/// rejected.</summary>
public sealed record CreateCountriesCommand(IReadOnlyList<CountryInput> Countries)
    : IRequest<Result>, ITransactional;
