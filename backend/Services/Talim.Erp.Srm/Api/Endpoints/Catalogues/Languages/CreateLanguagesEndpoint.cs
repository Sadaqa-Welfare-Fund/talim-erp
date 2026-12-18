using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.Languages.Commands.CreateLanguages;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.Languages;

/// <summary>Bulk-creates languages from a top-level JSON array; skips existing; responds 201 no body.</summary>
public sealed class CreateLanguagesEndpoint(IMediator mediator)
    : Endpoint<CreateLanguagesRequest, Results<Created, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post(CatalogueApiRoutes.Languages.Create);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Manage));
        Tags("Catalogues");
        Summary(s => s.Summary = "Creates one or more languages (skips existing).");
    }

    public override async Task<Results<Created, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CreateLanguagesRequest req, CancellationToken ct)
    {
        var result = await _mediator.Send(new CreateLanguagesCommand(req.Select(i => i.Name).ToList()), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Created(),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
