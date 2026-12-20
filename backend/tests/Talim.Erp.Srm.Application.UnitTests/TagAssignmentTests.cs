using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>The write-path existence check every taggable handler shares. It counts over the normalized set, so a
/// repeated id is one reference — never a false "does not exist".</summary>
public class TagAssignmentTests
{
    private readonly Mock<ITagRepository> _tags = new();

    private void Known(params Tag[] tags) =>
        _tags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(tags);

    [Fact]
    public async Task Nothing_named_is_valid_without_a_lookup()
    {
        Assert.Null(await TagAssignment.VerifyAsync(_tags.Object, [Guid.Empty], held: [], CancellationToken.None));

        _tags.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task A_repeated_known_id_is_valid()
    {
        var tag = Tag.Create("Follow-up");
        Known(tag);

        Assert.Null(await TagAssignment.VerifyAsync(_tags.Object, [tag.Id, tag.Id], held: [], CancellationToken.None));
    }

    [Fact]
    public async Task An_unknown_id_is_reported_on_TagIds()
    {
        var tag = Tag.Create("Follow-up");
        Known(tag);

        var error = await TagAssignment.VerifyAsync(_tags.Object, [tag.Id, Guid.NewGuid()], held: [], CancellationToken.None);

        Assert.NotNull(error);
        Assert.Equal("TagIds", error.Identifier);
        Assert.Equal("One or more tag ids do not exist.", error.ErrorMessage);
    }

    // ── Rule A: a retired tag cannot be newly assigned ───────────────────────

    [Fact]
    public async Task Adding_a_retired_tag_is_reported_on_TagIds()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        Known(retired);

        var error = await TagAssignment.VerifyAsync(_tags.Object, [retired.Id], held: [], CancellationToken.None);

        Assert.NotNull(error);
        Assert.Equal("TagIds", error.Identifier);
        Assert.Equal(TagAssignment.RetiredTagsMessage, error.ErrorMessage);
    }

    /// <summary>Editing an old record never fails because of tags it already carries: a retired tag the record
    /// holds is kept, it is only refused as a new assignment.</summary>
    [Fact]
    public async Task Keeping_a_held_retired_tag_is_valid()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        var active = Tag.Create("Follow-up");
        Known(retired, active);

        Assert.Null(await TagAssignment.VerifyAsync(
            _tags.Object, [retired.Id, active.Id], held: [retired.Id], CancellationToken.None));
    }

    /// <summary>An unknown id still wins over the retired check — it is the more basic error.</summary>
    [Fact]
    public async Task An_unknown_id_is_reported_before_a_retired_one()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        Known(retired);

        var error = await TagAssignment.VerifyAsync(
            _tags.Object, [retired.Id, Guid.NewGuid()], held: [], CancellationToken.None);

        Assert.Equal(TagAssignment.UnknownTagsMessage, error!.ErrorMessage);
    }

    // ── Cap ──────────────────────────────────────────────────────────────────

    [Fact]
    public void The_cap_counts_distinct_non_empty_ids()
    {
        var a = Guid.NewGuid();
        var atCap = Enumerable.Range(0, TagAssignment.MaxTagsPerRecord).Select(_ => Guid.NewGuid()).ToList();

        Assert.True(TagAssignment.WithinCap(atCap));
        Assert.True(TagAssignment.WithinCap([.. atCap, atCap[0], Guid.Empty]));
        Assert.False(TagAssignment.WithinCap([.. atCap, a]));
        Assert.True(TagAssignment.WithinCap(null));
    }
}
