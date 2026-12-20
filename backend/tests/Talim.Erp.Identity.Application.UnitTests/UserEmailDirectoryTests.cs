using Talim.Erp.Identity.Application.Contracts.External;
using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.Identity.Infrastructure.Services;

namespace Talim.Erp.Identity.Application.UnitTests;

/// <summary>
/// <c>IUserEmailDirectory</c> is what the Notifications module calls to resolve an email-channel recipient at
/// queue time. Its contract is null-means-no-data: an unknown id and a user whose mirrored email is empty both
/// resolve to null (the caller skips the send), while infrastructure faults propagate as exceptions so they are
/// classified as transient instead of silently skipping. The reference implementation never unit-tested its own
/// resolver; these tests exist so a regression in the real query path cannot hide behind handler-level mocks.
/// </summary>
public sealed class UserEmailDirectoryTests
{
    private static User SampleUser(string? email)
    {
        return User.Create(
            ExternalUserId.From(Guid.NewGuid().ToString()), "ana@org.au", email, "ana", "souza",
            DateTimeOffset.UtcNow);
    }

    private static (UserLookupService Service, Mock<IUserRepository> Repository) Build(User? found)
    {
        var users = new Mock<IUserRepository>();
        users.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(found);

        return (new UserLookupService(users.Object, new Mock<IExternalDirectoryClient>().Object), users);
    }

    [Fact]
    public async Task A_user_with_an_email_on_record_resolves()
    {
        var ana = SampleUser("ana@org.au");
        var (service, _) = Build(ana);

        var email = await service.GetEmailAsync(ana.Id, CancellationToken.None);

        Assert.Equal("ana@org.au", email);
    }

    /// <summary>The Users mirror's Email column is genuinely nullable — sync can create or update a row with
    /// no address. That row must resolve to null (skip), not to an empty string the email channel would then
    /// choke on at dispatch.</summary>
    [Fact]
    public async Task A_user_with_no_email_on_record_resolves_to_null()
    {
        var noAddress = SampleUser(email: null);
        var (service, _) = Build(noAddress);

        var email = await service.GetEmailAsync(noAddress.Id, CancellationToken.None);

        Assert.Null(email);
    }

    [Fact]
    public async Task An_unknown_id_resolves_to_null_rather_than_an_error()
    {
        var (service, _) = Build(found: null);

        var email = await service.GetEmailAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Null(email);
    }
}
