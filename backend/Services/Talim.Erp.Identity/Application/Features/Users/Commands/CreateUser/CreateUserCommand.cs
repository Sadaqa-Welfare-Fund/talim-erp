using Talim.Erp.Identity.Application.DTOs;
using Talim.Erp.SharedKernel.Behaviors;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Users.Commands.CreateUser;

/// <summary>
/// Provisions a user in Keycloak and mirrors the row locally. Serves both
/// <c>POST /api/identity/users</c> and <c>POST /api/identity/users/with-password</c>: the only difference between
/// them is <paramref name="TemporaryPassword"/>, which selects the directory call. Creating a user grants no role —
/// access is a deliberate second step through <c>POST /api/identity/users/{id}/roles</c>.
/// </summary>
/// <param name="Email">Used as both the email and the Keycloak username.</param>
/// <param name="DisplayName">Split on the first space into first and last name.</param>
/// <param name="TemporaryPassword">
/// When null the account is created without a credential (the user signs in through the external identity
/// provider). When set, the account is created with this password marked temporary.
/// </param>
public sealed record CreateUserCommand(string Email, string DisplayName, string? TemporaryPassword)
    : IRequest<Result<UserDto>>, ITransactional;
