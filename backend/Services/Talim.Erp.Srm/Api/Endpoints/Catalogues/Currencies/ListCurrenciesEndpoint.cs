using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Mappers;
using Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Queries.ListCurrencies;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.Currencies;

public sealed class ListCurrenciesEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<IReadOnlyCollection<CurrencyResponse>>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(CatalogueApiRoutes.Currencies.List);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Read));
        Tags("Catalogues");
        Summary(s => s.Summary = "Lists currencys, optionally filtered to active only.");
    }

    public override async Task<Results<Ok<IReadOnlyCollection<CurrencyResponse>>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var result = await _mediator.Send(new ListCurrenciesQuery(Query<bool?>("activeOnly", isRequired: false)), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok<IReadOnlyCollection<CurrencyResponse>>(
                result.Value.Select(CurrencyMappers.ToResponse).ToList()),
            _ => result.ToProblem(),
        };
    }
}
