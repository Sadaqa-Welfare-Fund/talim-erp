namespace Talim.Erp.ApiContracts.Identity.Responses;

/// <summary>
/// The current user's self-read (<c>GET /api/identity/me</c>): identity (token-first, mirror-enriched) plus the
/// DB-backed authorization set. <see cref="Id"/> is null until the user is mirrored locally; <see cref="Roles"/>
/// and <see cref="Permissions"/> are empty (fail-closed) for an unmirrored or unassigned user.
/// <para>
/// <see cref="IsActive"/> is the <b>local deactivation</b> flag — whether an administrator has switched the
/// account off — not a provisioning signal. An unmirrored caller has no row and so was never deactivated: they
/// read <c>true</c> while <see cref="Id"/> is null and <see cref="Roles"/>/<see cref="Permissions"/> are empty.
/// Consumers wanting "is this user provisioned?" MUST read <see cref="Id"/>; consumers gating access MUST read
/// <see cref="Permissions"/>/<see cref="Roles"/>, which are already fail-closed for both states.
/// </para>
/// </summary>
public sealed record MeResponse(
    Guid? Id,
    string ExternalId,
    string Username,
    string? Email,
    string? FirstName,
    string? LastName,
    string DisplayName,
    bool IsActive,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions);
