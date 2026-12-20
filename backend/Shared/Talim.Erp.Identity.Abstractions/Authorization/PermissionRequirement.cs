using Microsoft.AspNetCore.Authorization;

namespace Talim.Erp.Identity.Abstractions.Authorization;

public sealed class PermissionRequirement(string permissionKey) : IAuthorizationRequirement
{
    public string PermissionKey { get; } = permissionKey;
}
