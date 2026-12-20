using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Queries.GetCurrency;

public sealed record GetCurrencyQuery(Guid Id) : IRequest<Result<CurrencyDto>>;
