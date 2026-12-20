using Talim.Erp.Identity.Application.Contracts.Services;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace Talim.Erp.Identity.Infrastructure.Services;

/// <inheritdoc />
public sealed class SeedAdminPolicy(IOptions<AccessSeedOptions> options) : ISeedAdminPolicy
{
    private readonly AccessSeedOptions _seed = options.Value;

    public bool IsSeedAdmin(User user)
    {
        var subject = _seed.SeedAdminSubject?.Trim();
        if (!string.IsNullOrEmpty(subject)
            && string.Equals(user.ExternalId.Value, subject, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var email = user.Email?.Trim();
        return !string.IsNullOrEmpty(email)
            && _seed.SeedAdminEmails.Any(e => string.Equals(e?.Trim(), email, StringComparison.OrdinalIgnoreCase));
    }
}
