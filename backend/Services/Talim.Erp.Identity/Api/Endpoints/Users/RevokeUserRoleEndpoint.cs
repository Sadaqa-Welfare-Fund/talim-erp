using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Identity.Application.Features.Authorization.Commands.RevokeUserRole;
using Talim.Erp.Web;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using AuthzPermissions = Talim.Erp.Identity.Abstractions.Authorization.Permissions;

namespace Talim.Erp.Identity.Api.Endpoints.Users;

public sealed class RevokeUserRoleEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<NoContent, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Delete("/api/identity/users/{id}/roles/{roleId}");
        Policies(PermissionPolicy.For(AuthzPermissions.AuthzManage));
        Tags("Identity");
        Summary(summary =>
        {
            summary.Summary = "Revokes a role from the user. No-op success when the user does not hold the role. 409 when it " +
                "would remove the last active member who can manage access.";
        });
    }

    public override async Task<Results<NoContent, ProblemHttpResult>> ExecuteAsync(CancellationToken ct)
    {
        var userId = Route<Guid>("id");
        var roleId = Route<Guid>("roleId");
        var result = await _mediator.Send(new RevokeUserRoleCommand(userId, roleId), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.NoContent(),
            ResultStatus.Conflict => result.ToProblem(StatusCodes.Status409Conflict),
            _ => result.ToProblem()
        };
    }
}
