using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Commands.CreateDocumentTypes;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.DocumentTypes;

/// <summary>Bulk-creates document types from a top-level JSON array; skips existing; responds 201 no body.</summary>
public sealed class CreateDocumentTypesEndpoint(IMediator mediator)
    : Endpoint<CreateDocumentTypesRequest, Results<Created, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post(CatalogueApiRoutes.DocumentTypes.Create);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Manage));
        Tags("Catalogues");
        Summary(s => s.Summary = "Creates one or more document types (skips existing).");
    }

    public override async Task<Results<Created, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CreateDocumentTypesRequest req, CancellationToken ct)
    {
        var command = new CreateDocumentTypesCommand(
            req.Select(i => new CreateDocumentTypeInput(i.Name, i.Description)).ToList());
        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Created(),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
