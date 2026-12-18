using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.Cities.Mappers;
using Talim.Erp.Srm.Application.Features.Catalogues.Cities.Queries.GetCity;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.Cities;

public sealed class GetCityEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<CityResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(CatalogueApiRoutes.Cities.Get);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Read));
        Tags("Catalogues");
        Summary(s => s.Summary = "Gets a city by id.");
    }

    public override async Task<Results<Ok<CityResponse>, ProblemHttpResult>> ExecuteAsync(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetCityQuery(Route<Guid>("id")), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(CityMappers.ToResponse(result.Value)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
