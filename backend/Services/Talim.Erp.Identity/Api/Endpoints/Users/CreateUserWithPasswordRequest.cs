namespace Talim.Erp.Identity.Api.Endpoints.Users;

public sealed class CreateUserWithPasswordRequest
{
    /// <summary>Also used as the Keycloak username.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Split on the first space into first and last name.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Set on the Keycloak account as a temporary credential — the user must change it at first sign-in.</summary>
    public string TemporaryPassword { get; set; } = string.Empty;
}
