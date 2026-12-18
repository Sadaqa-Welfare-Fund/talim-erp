using Talim.Erp.Identity.Application.Contracts.External;
using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.Identity.Infrastructure.Services;

namespace Talim.Erp.Identity.Application.UnitTests;

/// <summary>
/// <c>IUserDisplayNameDirectory</c> is what another module calls to render the users it references but cannot
/// read. Two properties carry its weight: it resolves a whole set in one lookup — a page must not become one
/// query per row — and it does not filter by active state, so a record naming somebody who has left still reads
/// with their name.
/// </summary>
public sealed class UserDisplayNameDirectoryTests
{
    private static User SampleUser(string first, string last, bool active = true)
    {
        var user = User.Create(
            ExternalUserId.From(Guid.NewGuid().ToString()), $"{first}@org.au", $"{first}@org.au", first, last,
            DateTimeOffset.UtcNow);

        if (!active)
        {
            user.Deactivate();
        }

        return user;
    }

    private static (UserLookupService Service, Mock<IUserRepository> Repository) Build(params User[] found)
    {
        var users = new Mock<IUserRepository>();
        users.Setup(r => r.GetByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(found.ToList());

        return (new UserLookupService(users.Object, new Mock<IExternalDirectoryClient>().Object), users);
    }

    [Fact]
    public async Task A_set_resolves_in_one_lookup()
    {
        var ana = SampleUser("ana", "souza");
        var bilal = SampleUser("bilal", "khan");
        var (service, repository) = Build(ana, bilal);

        var names = await service.GetDisplayNamesAsync([ana.Id, bilal.Id], CancellationToken.None);

        Assert.Equal(2, names.Count);
        Assert.Equal(ana.DisplayName, names[ana.Id]);
        Assert.Equal(bilal.DisplayName, names[bilal.Id]);
        repository.Verify(
            r => r.GetByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>A page whose rows reference no user must cost no query — the short-circuit is the whole reason
    /// the seam is set-based rather than per-id.</summary>
    [Fact]
    public async Task An_empty_set_touches_the_repository_not_at_all()
    {
        var (service, repository) = Build();

        var names = await service.GetDisplayNamesAsync([], CancellationToken.None);

        Assert.Empty(names);
        repository.Verify(
            r => r.GetByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Repeated_and_empty_ids_collapse_before_the_lookup()
    {
        var ana = SampleUser("ana", "souza");
        var (service, repository) = Build(ana);
        List<Guid>? asked = null;
        repository.Setup(r => r.GetByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .Callback((IEnumerable<Guid> ids, CancellationToken _) => asked = ids.ToList())
            .ReturnsAsync([ana]);

        await service.GetDisplayNamesAsync([ana.Id, ana.Id, Guid.Empty], CancellationToken.None);

        Assert.Equal([ana.Id], asked);
    }

    /// <summary>The load-bearing difference from <c>IUserDirectory</c>: that seam refuses a deactivated user,
    /// this one still names them. Filtering here would blank the assignee of every historical record the moment
    /// an account is closed.</summary>
    [Fact]
    public async Task A_deactivated_user_is_still_named()
    {
        var gone = SampleUser("ana", "souza", active: false);
        var (service, _) = Build(gone);

        var names = await service.GetDisplayNamesAsync([gone.Id], CancellationToken.None);

        Assert.Equal(gone.DisplayName, names[gone.Id]);
    }

    /// <summary>An id the mirror has no row for is simply absent — the caller decides what a missing name means,
    /// and for a read that is a fallback rather than a failure.</summary>
    [Fact]
    public async Task An_unknown_id_is_absent_rather_than_an_error()
    {
        var (service, _) = Build();
        var unknown = Guid.NewGuid();

        var names = await service.GetDisplayNamesAsync([unknown], CancellationToken.None);

        Assert.False(names.ContainsKey(unknown));
    }
}
