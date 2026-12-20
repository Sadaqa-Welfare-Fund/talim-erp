using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Cities.Commands.UpdateCity;

/// <summary>Full-replace of a city's editable fields. No country id: the parent link is immutable, so there
/// is nothing to send and nothing to disagree with.</summary>
public sealed record UpdateCityCommand(Guid Id, string Name, bool IsActive)
    : IRequest<Result<CityDto>>, ITransactional;
