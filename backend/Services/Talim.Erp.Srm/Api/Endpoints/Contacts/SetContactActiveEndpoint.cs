using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.SetContactActive;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Contacts;

public sealed class SetContactActiveEndpoint(IMediator mediator)
    : Endpoint<SetContactActiveRequest, Results<Ok<ContactResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post(ContactApiRoutes.SetActive);
        Policies(PermissionPolicy.For(SrmPermissions.Contacts.Manage));
        Tags("Contacts");
        Summary(s => s.Summary = "Sets a contact's activeness (the Supplier two-state flag).");
    }

    public override async Task<Results<Ok<ContactResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        SetContactActiveRequest req, CancellationToken ct)
    {
        var command = new SetContactActiveCommand(Route<Guid>("id"), req.IsActive);

        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(ContactMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
