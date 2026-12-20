using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Queries.ListCurrencies;

public sealed record ListCurrenciesQuery(bool? ActiveOnly = null)
    : IRequest<Result<IReadOnlyCollection<CurrencyDto>>>;
