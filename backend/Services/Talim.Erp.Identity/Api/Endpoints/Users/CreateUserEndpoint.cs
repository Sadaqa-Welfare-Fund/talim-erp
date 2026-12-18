using Talim.Erp.ApiContracts.Identity.Responses;
using Talim.Erp.Identity.Application.Features.Users.Commands.CreateUser;
using Talim.Erp.Identity.Application.Mappers;
using Talim.Erp.Web;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using AuthzPermissions = Talim.Erp.Identity.Abstractions.Authorization.Permissions;

namespace Talim.Erp.Identity.Api.Endpoints.Users;

public sealed class CreateUserEndpoint(IMediator mediator)
    : Endpoint<CreateUserRequest, Results<Created<UserResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post("/api/identity/users");
        Policies(PermissionPolicy.For(AuthzPermissions.AuthzManage));
        Tags("Identity");
        Summary(summary =>
        {
            summary.Summary =
                "Provisions a user in Keycloak (enabled, no credential) and mirrors the row locally. " +
                "Creating a user grants NO role and therefore no permission: access is a deliberate second step " +
                "via POST /api/identity/users/{id}/roles. The user signs in through the external identity provider.";
        });
    }

    public override async Task<Results<Created<UserResponse>, ProblemHttpResult>> ExecuteAsync(
        CreateUserRequest req, CancellationToken ct)
    {
        var result = await _mediator.Send(
            new CreateUserCommand(req.Email, req.DisplayName, TemporaryPassword: null), ct);

        return result.Status switch
        {
            // Location points at the read route, which is keyed by externalId, while the roles route takes the
            // local Guid — the body carries both so a client can follow either.
            ResultStatus.Ok => TypedResults.Created(
                $"/api/identity/users/{result.Value.ExternalId}", UserMapper.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToProblem(StatusCodes.Status400BadRequest),
            ResultStatus.Conflict => result.ToProblem(StatusCodes.Status409Conflict),
            _ => result.ToProblem()
        };
    }
}
