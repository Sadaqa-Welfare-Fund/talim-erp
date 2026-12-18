using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Identity.Application.Features.Authorization.Commands.UpdateRole;
using Talim.Erp.Web;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using AuthzPermissions = Talim.Erp.Identity.Abstractions.Authorization.Permissions;

namespace Talim.Erp.Identity.Api.Endpoints.Authorization;

public sealed class UpdateRoleEndpoint(IMediator mediator)
    : Endpoint<UpdateRoleRequest, Results<NoContent, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put("/api/identity/authz/roles/{key}");
        Policies(PermissionPolicy.For(AuthzPermissions.AuthzManage));
        Tags("Authorization");
        Summary(summary =>
        {
            summary.Summary = "Updates a role's description. The role key is immutable.";
        });
    }

    public override async Task<Results<NoContent, ProblemHttpResult>> ExecuteAsync(UpdateRoleRequest req, CancellationToken ct)
    {
        var key = Route<string>("key") ?? string.Empty;
        var result = await _mediator.Send(new UpdateRoleCommand(key, req.Description), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.NoContent(),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem()
        };
    }
}
