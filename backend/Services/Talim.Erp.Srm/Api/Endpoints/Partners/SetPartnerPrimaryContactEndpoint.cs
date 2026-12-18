using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Partners.Commands.SetPartnerPrimaryContact;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Partners;

public sealed class SetPartnerPrimaryContactEndpoint(IMediator mediator)
    : Endpoint<SetPartnerPrimaryContactRequest, Results<Ok<PartnerResponse>, ValidationProblem, ProblemHttpResult>>
{
    public override void Configure()
    {
        Put(PartnerApiRoutes.PrimaryContact);
        Policies(PermissionPolicy.For(SrmPermissions.Partners.Manage));
        Tags("Partners");
        Summary(s => s.Summary = "Sets or clears a partner's primary contact.");
    }

    public override async Task<Results<Ok<PartnerResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        SetPartnerPrimaryContactRequest req, CancellationToken ct)
    {
        var result = await mediator.Send(new SetPartnerPrimaryContactCommand(Route<Guid>("id"), req.ContactId), ct);
        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(PartnerMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
