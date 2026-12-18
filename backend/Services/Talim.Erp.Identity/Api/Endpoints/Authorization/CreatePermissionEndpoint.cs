using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Identity.Application.Features.Authorization.Commands.CreatePermission;
using Talim.Erp.Web;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using AuthzPermissions = Talim.Erp.Identity.Abstractions.Authorization.Permissions;

namespace Talim.Erp.Identity.Api.Endpoints.Authorization;

public sealed class CreatePermissionEndpoint(IMediator mediator)
    : Endpoint<CreatePermissionRequest, Results<Created, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post("/api/identity/authz/permissions");
        Policies(PermissionPolicy.For(AuthzPermissions.AuthzManage));
        Tags("Authorization");
        Summary(summary =>
        {
            summary.Summary = "Creates a new non-system permission. Bumps the authz map version.";
        });
    }

    public override async Task<Results<Created, ProblemHttpResult>> ExecuteAsync(
        CreatePermissionRequest req, CancellationToken ct)
    {
        var result = await _mediator.Send(new CreatePermissionCommand(req.Key, req.Description), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Created(),
            ResultStatus.Invalid => result.ToProblem(StatusCodes.Status400BadRequest),
            ResultStatus.Conflict => result.ToProblem(StatusCodes.Status409Conflict),
            _ => result.ToProblem()
        };
    }
}

