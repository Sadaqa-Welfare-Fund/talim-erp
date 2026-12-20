using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Commands.UpdateCurrency;

public sealed record UpdateCurrencyCommand(Guid Id, string Code, string Name, bool IsActive)
    : IRequest<Result<CurrencyDto>>, ITransactional;
