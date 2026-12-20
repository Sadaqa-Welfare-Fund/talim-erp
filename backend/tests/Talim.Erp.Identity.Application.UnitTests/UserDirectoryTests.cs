using Talim.Erp.Identity.Application.Contracts.External;
using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.Identity.Infrastructure.Services;

namespace Talim.Erp.Identity.Application.UnitTests;

/// <summary>
/// <c>IUserDirectory</c> is what another module calls before storing a user reference it cannot foreign-key to.
/// Its whole value is the difference between "mirrored" and "mirrored and active" — an implementation that only
/// checked for a row would let a deactivated user be assigned as, say, a project manager.
/// </summary>
public sealed class UserDirectoryTests
{
    private static User SampleUser(bool active)
    {
        var user = User.Create(
            ExternalUserId.From(Guid.NewGuid().ToString()), "ana@org.au", "ana@org.au", "Ana", "Souza",
            DateTimeOffset.UtcNow);

        if (!active)
        {
            user.Deactivate();
        }

        return user;
    }

    private static UserLookupService Build(User? found)
    {
        var users = new Mock<IUserRepository>();
        users.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(found);

        return new UserLookupService(users.Object, new Mock<IExternalDirectoryClient>().Object);
    }

    [Fact]
    public async Task An_active_mirrored_user_is_accepted()
    {
        var service = Build(SampleUser(active: true));

        Assert.True(await service.IsActiveUserAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Fact]
    public async Task An_inactive_user_is_rejected()
    {
        var service = Build(SampleUser(active: false));

        Assert.False(await service.IsActiveUserAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Fact]
    public async Task An_unknown_id_is_rejected()
    {
        var service = Build(found: null);

        Assert.False(await service.IsActiveUserAsync(Guid.NewGuid(), CancellationToken.None));
    }
}
