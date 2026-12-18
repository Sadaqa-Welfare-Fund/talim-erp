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

/// <summary>
/// TEMPORARY — remove once the Keycloak realm's Google identity provider is configured. It exists so that accounts
/// able to sign in WITHOUT federated identity can be provisioned, which is the only way to exercise roles and
/// permissions end to end while federation is missing. Everything else about it matches
/// <see cref="CreateUserEndpoint"/>.
/// </summary>
public sealed class CreateUserWithPasswordEndpoint(
    IMediator mediator,
    IOptions<IdentityProvisioningOptions> provisioningOptions)
    : Endpoint<CreateUserWithPasswordRequest, Results<Created<UserResponse>, NotFound, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;
    private readonly IdentityProvisioningOptions _provisioningOptions = provisioningOptions.Value;

    public override void Configure()
    {
        Post("/api/identity/users/with-password");
        Policies(PermissionPolicy.For(AuthzPermissions.AuthzManage));
        Tags("Identity");
        Summary(summary =>
        {
            summary.Summary =
                "Provisions a user in Keycloak WITH a temporary password, so the account can sign in without " +
                "federated identity. Intended for testing roles and permissions while the external identity " +
                "provider is not yet configured. Disabled by default: returns 404 unless " +
                "Identity:Provisioning:AllowTemporaryPassword is enabled. Like the standard create, it grants no role.";
        });
    }

    public override async Task<Results<Created<UserResponse>, NotFound, ProblemHttpResult>> ExecuteAsync(
        CreateUserWithPasswordRequest req, CancellationToken ct)
    {
        // 404 rather than 403: a 403 would confirm the route exists. Checked before the command is sent so a
        // disabled deployment never reaches Keycloak.
        if (!_provisioningOptions.AllowTemporaryPassword)
        {
            return TypedResults.NotFound();
        }

        var result = await _mediator.Send(
            new CreateUserCommand(req.Email, req.DisplayName, req.TemporaryPassword), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Created(
                $"/api/identity/users/{result.Value.ExternalId}", UserMapper.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToProblem(StatusCodes.Status400BadRequest),
            ResultStatus.Conflict => result.ToProblem(StatusCodes.Status409Conflict),
            _ => result.ToProblem()
        };
    }
}
