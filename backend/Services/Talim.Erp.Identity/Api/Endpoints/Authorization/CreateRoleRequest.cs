namespace Talim.Erp.Identity.Api.Endpoints.Authorization;

public sealed class CreateRoleRequest
{
    public string Key { get; set; } = string.Empty;
    public string? Description { get; set; }
}
