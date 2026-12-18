using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Identity.Application.Features.Authorization;
using Talim.Erp.Identity.Application.Features.Authorization.Commands.CreateRole;
using Talim.Erp.Web;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using AuthzPermissions = Talim.Erp.Identity.Abstractions.Authorization.Permissions;

namespace Talim.Erp.Identity.Api.Endpoints.Authorization;

public sealed class CreateRoleEndpoint(IMediator mediator)
    : Endpoint<CreateRoleRequest, Results<Created<RoleDto>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post("/api/identity/authz/roles");
        Policies(PermissionPolicy.For(AuthzPermissions.AuthzManage));
        Tags("Authorization");
        Summary(summary =>
        {
            summary.Summary = "Creates a role in the app. The key is normalized (trimmed, lowercased) and must be unique.";
        });
    }

    public override async Task<Results<Created<RoleDto>, ProblemHttpResult>> ExecuteAsync(
        CreateRoleRequest req, CancellationToken ct)
    {
        var result = await _mediator.Send(new CreateRoleCommand(req.Key, req.Description), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Created($"/api/identity/authz/roles/{result.Value.Key}", result.Value),
            ResultStatus.Invalid => result.ToProblem(StatusCodes.Status400BadRequest),
            ResultStatus.Conflict => result.ToProblem(StatusCodes.Status409Conflict),
            _ => result.ToProblem()
        };
    }
}
