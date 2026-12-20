using Talim.Erp.Srm.Domain.Common.Tags;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>The shared tag-set mechanics every taggable aggregate delegates to. Replacement is a diff, not a
/// clear-and-re-add: links the record already holds are left untouched, so an unchanged set produces no change
/// tracker churn and later rules can tell a held tag from a newly added one.</summary>
public class TagLinksTests
{
    private sealed class TestLink : TagLink
    {
        public TestLink(Guid tagId)
            : base(tagId)
        {
        }
    }

    private static List<TestLink> Links(params Guid[] ids) => ids.Select(id => new TestLink(id)).ToList();

    private static void Replace(List<TestLink> links, IEnumerable<Guid>? ids) =>
        TagLinks.Replace(links, ids, id => new TestLink(id));

    [Fact]
    public void Normalize_DropsEmptyIdsAndDuplicates()
    {
        var a = Guid.NewGuid();

        Assert.Equal([a], TagLinks.Normalize([a, Guid.Empty, a]));
    }

    [Fact]
    public void Normalize_Null_IsEmpty()
    {
        Assert.Empty(TagLinks.Normalize(null));
    }

    [Fact]
    public void Replace_KeepsTheHeldLinkInstance()
    {
        var a = Guid.NewGuid();
        var links = Links(a);
        var held = links[0];

        Replace(links, [a]);

        Assert.Same(held, Assert.Single(links));
    }

    [Fact]
    public void Replace_PartialOverlap_RemovesMissingAddsNewKeepsShared()
    {
        var (a, b, c) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var links = Links(a, b);
        var heldB = links.Single(l => l.TagId == b);

        Replace(links, [b, c]);

        Assert.Equal(new[] { b, c }.Order(), links.Select(l => l.TagId).Order());
        Assert.Same(heldB, links.Single(l => l.TagId == b));
    }

    [Fact]
    public void Replace_DropsEmptyIdsAndDuplicates()
    {
        var a = Guid.NewGuid();
        var links = Links();

        Replace(links, [a, a, Guid.Empty]);

        Assert.Equal([a], links.Select(l => l.TagId));
    }

    [Fact]
    public void Replace_Null_Clears()
    {
        var links = Links(Guid.NewGuid(), Guid.NewGuid());

        Replace(links, null);

        Assert.Empty(links);
    }

    // ── Filter ───────────────────────────────────────────────────────────────

    private sealed class Owner(params Guid[] tags)
    {
        public IReadOnlyCollection<TestLink> Tags { get; } = Links(tags);
    }

    private static bool Matches(Owner owner, IEnumerable<Guid>? ids) =>
        TagLinks.CarryingAll<Owner, TestLink>(o => o.Tags, ids).All(p => p.Compile()(owner));

    [Fact]
    public void CarryingAll_OneConjunctPerDistinctNonEmptyId()
    {
        var a = Guid.NewGuid();

        Assert.Single(TagLinks.CarryingAll<Owner, TestLink>(o => o.Tags, [a, a, Guid.Empty]));
    }

    [Fact]
    public void CarryingAll_RequiresEveryNamedTag()
    {
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());

        Assert.True(Matches(new Owner(a, b), [a, b]));
        Assert.False(Matches(new Owner(a), [a, b]));
    }

    [Fact]
    public void CarryingAll_NothingNamed_AddsNoPredicate()
    {
        Assert.Empty(TagLinks.CarryingAll<Owner, TestLink>(o => o.Tags, null));
    }
}
