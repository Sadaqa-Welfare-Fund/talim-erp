using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Identity.Application.Features.Authorization.Commands.UpdatePermission;
using Talim.Erp.Web;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using AuthzPermissions = Talim.Erp.Identity.Abstractions.Authorization.Permissions;

namespace Talim.Erp.Identity.Api.Endpoints.Authorization;

public sealed class UpdatePermissionEndpoint(IMediator mediator)
    : Endpoint<UpdatePermissionRequest, Results<NoContent, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put("/api/identity/authz/permissions/{id}");
        Policies(PermissionPolicy.For(AuthzPermissions.AuthzManage));
        Tags("Authorization");
        Summary(summary =>
        {
            summary.Summary = "Updates a non-system permission's description. System permissions are edit-protected.";
        });
    }

    public override async Task<Results<NoContent, ProblemHttpResult>> ExecuteAsync(UpdatePermissionRequest req, CancellationToken ct)
    {
        var id = Route<Guid>("id");
        var result = await _mediator.Send(new UpdatePermissionCommand(id, req.Description), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.NoContent(),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            ResultStatus.Forbidden => result.ToProblem(StatusCodes.Status403Forbidden),
            _ => result.ToProblem()
        };
    }
}
