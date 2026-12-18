using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Identity.Application.Features.Authorization.Commands.AssignUserRole;
using Talim.Erp.Web;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using AuthzPermissions = Talim.Erp.Identity.Abstractions.Authorization.Permissions;

namespace Talim.Erp.Identity.Api.Endpoints.Users;

public sealed class AssignUserRoleEndpoint(IMediator mediator)
    : Endpoint<AssignUserRoleRequest, Results<NoContent, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post("/api/identity/users/{id}/roles");
        Policies(PermissionPolicy.For(AuthzPermissions.AuthzManage));
        Tags("Identity");
        Summary(summary =>
        {
            summary.Summary =
                "Assigns a role (by key) to the user. Idempotent: re-assigning a held role succeeds without duplicating. " +
                "This is step two of provisioning — POST /api/identity/users creates a user holding no role, so this " +
                "call is what grants any access at all.";
        });
    }

    public override async Task<Results<NoContent, ProblemHttpResult>> ExecuteAsync(
        AssignUserRoleRequest req, CancellationToken ct)
    {
        var userId = Route<Guid>("id");
        var result = await _mediator.Send(new AssignUserRoleCommand(userId, req.RoleKey), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.NoContent(),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            ResultStatus.Invalid => result.ToProblem(StatusCodes.Status400BadRequest),
            ResultStatus.Conflict => result.ToProblem(StatusCodes.Status409Conflict),
            _ => result.ToProblem()
        };
    }
}
