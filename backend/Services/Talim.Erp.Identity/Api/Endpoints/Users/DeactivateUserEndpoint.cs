using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Identity.Application.Features.Users.Commands.DeactivateUser;
using Talim.Erp.Web;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using AuthzPermissions = Talim.Erp.Identity.Abstractions.Authorization.Permissions;

namespace Talim.Erp.Identity.Api.Endpoints.Users;

public sealed class DeactivateUserEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<NoContent, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post("/api/identity/users/{id}/deactivate");
        Policies(PermissionPolicy.For(AuthzPermissions.AuthzManage));
        Tags("Identity");
        Summary(summary =>
        {
            summary.Summary = "Deactivates the member: disabled in Keycloak, sessions ended, every role revoked (audited). Reversible. 409 for self, the seed admin, the last access manager or a deleted member; 502 when Keycloak refuses.";
        });
    }

    public override async Task<Results<NoContent, ProblemHttpResult>> ExecuteAsync(CancellationToken ct)
    {
        // The id is only ever the local Guid — never the Keycloak external id.
        var userId = Route<Guid>("id");
        var result = await _mediator.Send(new DeactivateUserCommand(userId), ct);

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
