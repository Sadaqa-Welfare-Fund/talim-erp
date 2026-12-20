using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.TaskTypes.Commands.CreateTaskTypes;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.TaskTypes;

/// <summary>Bulk-creates task types from a top-level JSON array; skips existing; responds 201 no body.</summary>
public sealed class CreateTaskTypesEndpoint(IMediator mediator)
    : Endpoint<CreateTaskTypesRequest, Results<Created, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post(CatalogueApiRoutes.TaskTypes.Create);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Manage));
        Tags("Catalogues");
        Summary(s => s.Summary = "Creates one or more task types (skips existing).");
    }

    public override async Task<Results<Created, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CreateTaskTypesRequest req, CancellationToken ct)
    {
        var result = await _mediator.Send(new CreateTaskTypesCommand(req.Select(i => i.Name).ToList()), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Created(),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
