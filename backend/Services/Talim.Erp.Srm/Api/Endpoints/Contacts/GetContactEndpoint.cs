using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;
using Talim.Erp.Srm.Application.Features.Contacts.Queries.GetContact;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Contacts;

public sealed class GetContactEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<ContactResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(ContactApiRoutes.Get);
        Policies(PermissionPolicy.For(SrmPermissions.Contacts.Read));
        Tags("Contacts");
        Summary(s => s.Summary = "Gets a contact by id.");
    }

    public override async Task<Results<Ok<ContactResponse>, ProblemHttpResult>> ExecuteAsync(CancellationToken ct)
    {
        var id = Route<Guid>("id");
        var result = await _mediator.Send(new GetContactQuery(id), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(ContactMappers.ToResponse(result.Value)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
