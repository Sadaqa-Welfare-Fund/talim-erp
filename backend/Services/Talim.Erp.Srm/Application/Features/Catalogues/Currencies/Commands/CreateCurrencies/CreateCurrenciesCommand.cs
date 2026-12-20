using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Commands.CreateCurrencies;

/// <summary>One currency to create — its ISO code and name.</summary>
public sealed record CurrencyInput(string Code, string Name);

/// <summary>Bulk create: currencies keyed by ISO code, skip-existing + de-duplicated by code (idempotent).</summary>
public sealed record CreateCurrenciesCommand(IReadOnlyList<CurrencyInput> Currencies)
    : IRequest<Result>, ITransactional;
