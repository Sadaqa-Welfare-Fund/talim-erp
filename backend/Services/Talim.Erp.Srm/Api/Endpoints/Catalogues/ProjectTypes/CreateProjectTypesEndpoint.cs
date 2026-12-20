using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Commands.CreateProjectTypes;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.ProjectTypes;

/// <summary>Bulk-creates project types from a top-level JSON array; skips existing; responds 201 no body.</summary>
public sealed class CreateProjectTypesEndpoint(IMediator mediator)
    : Endpoint<CreateProjectTypesRequest, Results<Created, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post(CatalogueApiRoutes.ProjectTypes.Create);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Manage));
        Tags("Catalogues");
        Summary(s => s.Summary = "Creates one or more project types (skips existing).");
    }

    public override async Task<Results<Created, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CreateProjectTypesRequest req, CancellationToken ct)
    {
        var result = await _mediator.Send(new CreateProjectTypesCommand(req.Select(i => i.Name).ToList()), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Created(),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
