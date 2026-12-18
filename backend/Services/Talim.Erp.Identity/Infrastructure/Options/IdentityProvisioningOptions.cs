namespace Talim.Erp.Identity.Infrastructure.Options;

/// <summary>
/// Settings for admin-driven user provisioning (<c>Identity:Provisioning</c>).
/// </summary>
public sealed class IdentityProvisioningOptions
{
    /// <summary>
    /// Whether <c>POST /api/identity/users/with-password</c> is available. Default <c>false</c>, and that default is
    /// the security posture rather than an oversight: provisioning an account with a password creates a sign-in path
    /// that bypasses federated identity, so it must stay off wherever an external identity provider is the intended
    /// login. It exists to provision accounts that can actually sign in while that federation is not yet configured.
    /// When <c>false</c> the endpoint answers <c>404</c> — it is still additionally gated on <c>authz.manage</c>.
    /// </summary>
    public bool AllowTemporaryPassword { get; set; }
}
