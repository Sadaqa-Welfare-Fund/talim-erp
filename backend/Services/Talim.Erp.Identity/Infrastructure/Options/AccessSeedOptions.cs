namespace Talim.Erp.Identity.Infrastructure.Options;

/// <summary>
/// Configuration for the bootstrap access seed (<c>SeedAccessAdminTask</c>) that ensures at least one user holds
/// the bootstrap admin role before the authorization resolver flips to DB-sourced roles (ADR-0009 C2).
/// </summary>
public sealed class AccessSeedOptions
{
    public const string SectionName = "Access";

    /// <summary>
    /// If set, ensure the user whose external id (Keycloak <c>sub</c>) matches this value holds the bootstrap
    /// admin role. This path also provisions a minimal <c>User</c> row when the subject is not yet synced, so it
    /// works on a fresh deployment without any Keycloak admin API call.
    /// </summary>
    public string? SeedAdminSubject { get; set; }

    /// <summary>
    /// Ensure any already-synced user whose email (case-insensitive) is in this list holds the bootstrap admin
    /// role. Unlike <see cref="SeedAdminSubject"/>, this path does NOT provision a <c>User</c> row (no stable
    /// external id to key it by). Supplied via configuration (<c>Access:SeedAdminEmails</c>); defaults to empty.
    /// </summary>
    public List<string> SeedAdminEmails { get; set; } = new();
}
