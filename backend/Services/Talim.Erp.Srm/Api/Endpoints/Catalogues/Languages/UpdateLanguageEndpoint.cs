using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.Languages.Commands.UpdateLanguage;
using Talim.Erp.Srm.Application.Features.Catalogues.Languages.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.Languages;

public sealed class UpdateLanguageEndpoint(IMediator mediator)
    : Endpoint<UpdateLanguageRequest, Results<Ok<LanguageResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put(CatalogueApiRoutes.Languages.Update);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Manage));
        Tags("Catalogues");
        Summary(s => s.Summary = "Replaces a language's editable fields in full.");
    }

    public override async Task<Results<Ok<LanguageResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        UpdateLanguageRequest req, CancellationToken ct)
    {
        var command = new UpdateLanguageCommand(Route<Guid>("id"), req.Name, req.IsActive);
        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(LanguageMappers.ToResponse(result.Value)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
