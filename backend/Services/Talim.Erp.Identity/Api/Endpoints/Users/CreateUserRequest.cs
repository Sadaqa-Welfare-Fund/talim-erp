namespace Talim.Erp.Identity.Api.Endpoints.Users;

public sealed class CreateUserRequest
{
    /// <summary>Also used as the Keycloak username.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Split on the first space into first and last name.</summary>
    public string DisplayName { get; set; } = string.Empty;
}
