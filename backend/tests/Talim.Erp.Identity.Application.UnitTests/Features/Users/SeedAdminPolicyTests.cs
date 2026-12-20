using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.Identity.Infrastructure.Options;
using Talim.Erp.Identity.Infrastructure.Services;
using Microsoft.Extensions.Options;

namespace Talim.Erp.Identity.Application.UnitTests.Features.Users;

public sealed class SeedAdminPolicyTests
{
    private static User UserWith(string externalId, string? email)
        => User.Create(ExternalUserId.From(externalId), "jdoe", email, null, null, DateTimeOffset.UtcNow);

    private static SeedAdminPolicy Policy(string? subject = null, params string[] emails)
        => new(Options.Create(new AccessSeedOptions { SeedAdminSubject = subject, SeedAdminEmails = [.. emails] }));

    [Fact]
    public void Matches_the_configured_subject_case_insensitively()
    {
        var policy = Policy(subject: "ABC-123");

        Assert.True(policy.IsSeedAdmin(UserWith("abc-123", null)));
        Assert.False(policy.IsSeedAdmin(UserWith("other", null)));
    }

    [Fact]
    public void Matches_a_configured_email_ignoring_case_and_whitespace()
    {
        var policy = Policy(null, "  Admin@Talim.org ");

        Assert.True(policy.IsSeedAdmin(UserWith("x", "admin@talim.ORG")));
        Assert.False(policy.IsSeedAdmin(UserWith("x", "someone@talim.org")));
    }

    [Fact]
    public void Nothing_configured_is_never_a_seed_admin()
    {
        Assert.False(Policy().IsSeedAdmin(UserWith("abc", "admin@talim.org")));
    }

    [Fact]
    public void User_without_email_does_not_match_the_email_list()
    {
        Assert.False(Policy(null, "admin@talim.org").IsSeedAdmin(UserWith("abc", null)));
    }
}
