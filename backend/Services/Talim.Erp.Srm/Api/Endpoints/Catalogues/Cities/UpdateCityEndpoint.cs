using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.Cities.Commands.UpdateCity;
using Talim.Erp.Srm.Application.Features.Catalogues.Cities.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.Cities;

public sealed class UpdateCityEndpoint(IMediator mediator)
    : Endpoint<UpdateCityRequest, Results<Ok<CityResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put(CatalogueApiRoutes.Cities.Update);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Manage));
        Tags("Catalogues");
        Summary(s => s.Summary =
            "Replaces a city's editable fields in full, and retires or restores it through its active state. " +
            "The country is not among them — a city cannot be moved to another country. There is no delete: " +
            "a city stays on record so an address or project referencing it always resolves.");
    }

    public override async Task<Results<Ok<CityResponse>, ValidationProblem, ProblemHttpResult>>
        ExecuteAsync(UpdateCityRequest req, CancellationToken ct)
    {
        var command = new UpdateCityCommand(Route<Guid>("id"), req.Name, req.IsActive);
        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(CityMappers.ToResponse(result.Value)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
