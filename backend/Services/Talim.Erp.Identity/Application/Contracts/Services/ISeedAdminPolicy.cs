using Talim.Erp.Identity.Domain.Aggregates.User;

namespace Talim.Erp.Identity.Application.Contracts.Services;

/// <summary>
/// Whether a user is the configured bootstrap (seed) admin (<c>Access:SeedAdminSubject</c> /
/// <c>Access:SeedAdminEmails</c>). The seed task re-grants that user the bootstrap role on every boot, so the
/// lifecycle commands refuse to deactivate or delete them — the configuration must change first.
/// </summary>
public interface ISeedAdminPolicy
{
    bool IsSeedAdmin(User user);
}
