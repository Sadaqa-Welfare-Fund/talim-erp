using Talim.Erp.Identity.Application.Features.Users.Commands.TriggerUserSync;
using Talim.Erp.Web;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using AuthzPermissions = Talim.Erp.Identity.Abstractions.Authorization.Permissions;

namespace Talim.Erp.Identity.Api.Endpoints.Users;

public sealed class TriggerUserSyncEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<NoContent, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post("/api/identity/users/sync");
        Policies(PermissionPolicy.For(AuthzPermissions.AuthzManage));
        Tags("Identity");
        Summary(summary =>
        {
            summary.Summary = "Triggers an immediate run of the Keycloak user mirror job (out of band from its schedule).";
        });
    }

    public override async Task<Results<NoContent, ProblemHttpResult>> ExecuteAsync(CancellationToken ct)
    {
        var result = await _mediator.Send(new TriggerUserSyncCommand(), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.NoContent(),
            _ => result.ToProblem()
        };
    }
}
