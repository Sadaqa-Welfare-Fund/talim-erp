using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.Cities.Commands.CreateCities;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.Cities;

/// <summary>Bulk-creates cities for the country in the route from a top-level JSON array; skips existing;
/// responds 201 no body.</summary>
public sealed class CreateCitiesEndpoint(IMediator mediator)
    : Endpoint<CreateCitiesRequest, Results<Created, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post(CatalogueApiRoutes.Cities.Create);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Manage));
        Tags("Catalogues");
        Summary(s => s.Summary =
            "Creates one or more cities for the country in the route. A city is always created under a " +
            "country and cannot be moved afterwards. Names already present under that country are skipped " +
            "without being reported; the same name under a different country is a separate city and is created.");
    }

    public override async Task<Results<Created, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CreateCitiesRequest req, CancellationToken ct)
    {
        var command = new CreateCitiesCommand(
            Route<Guid>("countryId"),
            req.Select(i => i.Name).ToList());

        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Created(),
            // Covers an unknown country as well as a bad payload: both are inputs the caller fixes.
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
