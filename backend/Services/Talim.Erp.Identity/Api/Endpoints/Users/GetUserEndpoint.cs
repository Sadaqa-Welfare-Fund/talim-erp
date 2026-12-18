using Talim.Erp.ApiContracts.Identity.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Identity.Application.Features.Users.Queries.GetUser;
using Talim.Erp.Identity.Application.Mappers;
using Talim.Erp.Web;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using AuthzPermissions = Talim.Erp.Identity.Abstractions.Authorization.Permissions;

namespace Talim.Erp.Identity.Api.Endpoints.Users;

public sealed class GetUserEndpoint(IMediator mediator) : EndpointWithoutRequest<Results<Ok<UserResponse>, NotFound<IdentityErrorResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get("/api/identity/users/{externalId}");
        Policies(PermissionPolicy.For(AuthzPermissions.AuthzRead));
        Tags("Identity");
        Summary(summary =>
        {
            summary.Summary = "Gets a user by their external (Keycloak) ID.";
        });
    }

    public override async Task<Results<Ok<UserResponse>, NotFound<IdentityErrorResponse>, ProblemHttpResult>> ExecuteAsync(CancellationToken ct)
    {
        var externalId = Route<string>("externalId") ?? string.Empty;
        var result = await _mediator.Send(new GetUserQuery(externalId), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(UserMapper.ToResponse(result.Value)),
            ResultStatus.NotFound => TypedResults.NotFound(new IdentityErrorResponse(result.Errors.ToArray())),
            _ => result.ToProblem()
        };
    }
}
