using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Commands.UpdateCurrency;
using Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.Currencies;

public sealed class UpdateCurrencyEndpoint(IMediator mediator)
    : Endpoint<UpdateCurrencyRequest, Results<Ok<CurrencyResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put(CatalogueApiRoutes.Currencies.Update);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Manage));
        Tags("Catalogues");
        Summary(s => s.Summary = "Replaces a currency's editable fields in full.");
    }

    public override async Task<Results<Ok<CurrencyResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        UpdateCurrencyRequest req, CancellationToken ct)
    {
        var command = new UpdateCurrencyCommand(Route<Guid>("id"), req.Code, req.Name, req.IsActive);
        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(CurrencyMappers.ToResponse(result.Value)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
