using Microsoft.Extensions.Logging.Abstractions;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Common;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Naming the actor behind a page of activity rows. Four properties carry the weight: one lookup for the whole
/// page, no lookup at all when there is nothing to resolve, no filtering, and every unhappy stamp degrading
/// rather than failing the read.
/// </summary>
public class ActivityActorNameResolverTests
{
    private readonly Mock<IUserDisplayNameDirectory> _users = new();

    private ActivityActorNameResolver Resolver() =>
        new(_users.Object, NullLogger<ActivityActorNameResolver>.Instance);

    private void SetupUsers(params (Guid Id, string Name)[] users) =>
        _users.Setup(d => d.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(users.ToDictionary(u => u.Id, u => u.Name));

    [Fact]
    public async Task Names_the_user_a_stamp_resolves_to()
    {
        var writer = Guid.NewGuid();
        SetupUsers((writer, "Ana Silva"));

        var actors = await Resolver().ResolveForListAsync([writer.ToString()], CancellationToken.None);
        var actor = actors.ActorFor(writer.ToString());

        Assert.NotNull(actor);
        Assert.Equal(writer, actor.Id);
        Assert.Equal("Ana Silva", actor.Name);
    }

    /// <summary>The degradation `srm-user-references` requires: the stamp carries no foreign key and this
    /// module has no users table, so an id the mirror has not seen renders visibly wrong rather than as a
    /// 500.</summary>
    [Fact]
    public async Task Falls_back_to_the_id_when_the_mirror_has_no_row()
    {
        var unmirrored = Guid.NewGuid();
        SetupUsers();

        var actors = await Resolver().ResolveForListAsync([unmirrored.ToString()], CancellationToken.None);
        var actor = actors.ActorFor(unmirrored.ToString());

        Assert.NotNull(actor);
        Assert.Equal(unmirrored, actor.Id);
        Assert.Equal(unmirrored.ToString(), actor.Name);
    }

    /// <summary>A stamp holds a local user UUID by contract, so a value that is not one is a data anomaly, not
    /// a second supported format. It is dropped rather than passed through as a name — the heuristic that
    /// would pass it through is the one `InAppNotificationChannel` removed for mis-routing GUID-shaped
    /// external subjects.</summary>
    [Fact]
    public async Task An_unparseable_stamp_yields_no_actor()
    {
        var actors = await Resolver().ResolveForListAsync(["not-a-guid"], CancellationToken.None);

        Assert.Null(actors.ActorFor("not-a-guid"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task An_absent_stamp_yields_no_actor(string? stamp)
    {
        var actors = await Resolver().ResolveForListAsync([stamp], CancellationToken.None);

        Assert.Null(actors.ActorFor(stamp));
    }

    /// <summary>The whole reason the seam takes a set. Three rows written by the same person are one distinct
    /// id, and a page is one call however many rows it holds.</summary>
    [Fact]
    public async Task Resolves_a_page_in_one_lookup_over_the_distinct_ids()
    {
        var writer = Guid.NewGuid();
        var other = Guid.NewGuid();
        SetupUsers((writer, "Ana Silva"), (other, "Bruno Costa"));

        var actors = await Resolver().ResolveForListAsync(
            [writer.ToString(), writer.ToString(), other.ToString(), writer.ToString()],
            CancellationToken.None);

        _users.Verify(
            d => d.GetDisplayNamesAsync(
                It.Is<IEnumerable<Guid>>(ids => ids.Count() == 2), It.IsAny<CancellationToken>()),
            Times.Once);
        Assert.Equal("Ana Silva", actors.ActorFor(writer.ToString())!.Name);
        Assert.Equal("Bruno Costa", actors.ActorFor(other.ToString())!.Name);
    }

    /// <summary>Not a micro-optimisation: an activity tab on a freshly seeded environment is exactly this
    /// page.</summary>
    [Fact]
    public async Task A_page_with_nothing_to_resolve_queries_nothing()
    {
        var actors = await Resolver().ResolveForListAsync(
            [null, "", "not-a-guid"], CancellationToken.None);

        _users.Verify(
            d => d.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()),
            Times.Never);
        Assert.Null(actors.ActorFor(null));
        Assert.Null(actors.ActorFor("not-a-guid"));
    }

    /// <summary>The seam does not filter by active state, and the resolver must not add a filter of its own:
    /// a row written by somebody who has since left still reads with their name, which is the point of keeping
    /// the record.</summary>
    [Fact]
    public async Task A_deactivated_user_is_still_named()
    {
        var departed = Guid.NewGuid();
        SetupUsers((departed, "Carla Mendes"));

        var actors = await Resolver().ResolveForListAsync([departed.ToString()], CancellationToken.None);

        Assert.Equal("Carla Mendes", actors.ActorFor(departed.ToString())!.Name);
    }

    /// <summary>A page mixing resolvable and unresolvable stamps resolves what it can and drops the rest,
    /// rather than failing the whole read over one bad row.</summary>
    [Fact]
    public async Task A_mixed_page_resolves_what_it_can()
    {
        var writer = Guid.NewGuid();
        SetupUsers((writer, "Ana Silva"));

        var actors = await Resolver().ResolveForListAsync(
            [writer.ToString(), null, "not-a-guid"], CancellationToken.None);

        Assert.Equal("Ana Silva", actors.ActorFor(writer.ToString())!.Name);
        Assert.Null(actors.ActorFor(null));
        Assert.Null(actors.ActorFor("not-a-guid"));
    }
}
