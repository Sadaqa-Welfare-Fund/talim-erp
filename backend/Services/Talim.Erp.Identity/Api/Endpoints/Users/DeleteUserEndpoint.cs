using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Identity.Application.Features.Users.Commands.DeleteUser;
using Talim.Erp.Web;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using AuthzPermissions = Talim.Erp.Identity.Abstractions.Authorization.Permissions;

namespace Talim.Erp.Identity.Api.Endpoints.Users;

public sealed class DeleteUserEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<NoContent, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Delete("/api/identity/users/{id}");
        Policies(PermissionPolicy.For(AuthzPermissions.AuthzManage));
        Tags("Identity");
        Summary(summary =>
        {
            summary.Summary = "Deletes the member: Keycloak account deleted, local row soft-deleted (history keeps the name), every role revoked (audited). Final. No-op when already deleted. 409 for self, the seed admin or the last access manager; 502 when Keycloak refuses.";
        });
    }

    public override async Task<Results<NoContent, ProblemHttpResult>> ExecuteAsync(CancellationToken ct)
    {
        // The id is only ever the local Guid — never the Keycloak external id.
        var userId = Route<Guid>("id");
        var result = await _mediator.Send(new DeleteUserCommand(userId), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.NoContent(),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            ResultStatus.Conflict => result.ToProblem(StatusCodes.Status409Conflict),
            ResultStatus.Unavailable => result.ToProblem(StatusCodes.Status502BadGateway, "Bad Gateway"),
            _ => result.ToProblem()
        };
    }
}
