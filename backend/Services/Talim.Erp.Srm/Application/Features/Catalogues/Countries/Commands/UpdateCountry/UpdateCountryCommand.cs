using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Countries.Commands.UpdateCountry;

public sealed record UpdateCountryCommand(Guid Id, string Name, string Code, bool IsActive)
    : IRequest<Result<CountryDto>>, ITransactional;
