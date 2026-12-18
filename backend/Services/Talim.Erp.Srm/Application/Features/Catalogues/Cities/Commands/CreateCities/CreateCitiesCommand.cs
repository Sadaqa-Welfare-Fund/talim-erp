using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Cities.Commands.CreateCities;

/// <summary>Bulk create: a list of city names for one country, skip-existing + de-duplicated (idempotent).
/// The country comes from the route, not the payload.</summary>
public sealed record CreateCitiesCommand(Guid CountryId, IReadOnlyList<string> Names)
    : IRequest<Result>, ITransactional;
