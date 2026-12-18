using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Identity.Application.Features.Authorization;
using Talim.Erp.Identity.Application.Features.Authorization.Queries.ListUserRoleHistory;
using Talim.Erp.Web;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using AuthzPermissions = Talim.Erp.Identity.Abstractions.Authorization.Permissions;

namespace Talim.Erp.Identity.Api.Endpoints.Users;

public sealed class GetUserRoleHistoryEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<IReadOnlyList<UserRoleHistoryDto>>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get("/api/identity/users/{id}/roles/history");
        Policies(PermissionPolicy.For(AuthzPermissions.AuthzRead));
        Tags("Identity");
        Summary(summary =>
        {
            summary.Summary = "Lists a user's role assignment history (assigned/revoked), most recent first.";
        });
    }

    public override async Task<Results<Ok<IReadOnlyList<UserRoleHistoryDto>>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var userId = Route<Guid>("id");
        var result = await _mediator.Send(new ListUserRoleHistoryQuery(userId), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(result.Value),
            _ => result.ToProblem()
        };
    }
}
