namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// Partner carries tags through the shared tag core, like TaskItem: full replace, normalized, diffed. These pin
/// the wiring — the rules themselves are <c>TagLinksTests</c>'.
/// </summary>
public class PartnerTagsTests
{
    [Fact]
    public void NewPartner_HasNoTags()
    {
        var partner = PartnerTestData.ValidPartner();

        Assert.Empty(partner.Tags);
        Assert.Empty(partner.TagIds);
    }

    [Fact]
    public void SetTags_ReplacesTheWholeSet()
    {
        var partner = PartnerTestData.ValidPartner();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        partner.SetTags([first]);
        partner.SetTags([second]);

        Assert.Equal([second], partner.TagIds);
    }

    [Fact]
    public void SetTags_DeDuplicatesAndDropsEmptyIds()
    {
        var partner = PartnerTestData.ValidPartner();
        var tagId = Guid.NewGuid();

        partner.SetTags([tagId, tagId, Guid.Empty]);

        Assert.Equal([tagId], partner.TagIds);
    }

    [Fact]
    public void SetTags_LeavesHeldLinksUntouched()
    {
        var partner = PartnerTestData.ValidPartner();
        var kept = Guid.NewGuid();
        partner.SetTags([kept]);
        var held = partner.Tags.Single();

        partner.SetTags([kept, Guid.NewGuid()]);

        Assert.Same(held, partner.Tags.Single(t => t.TagId == kept));
    }

    [Fact]
    public void SetTags_WithNothing_ClearsThem()
    {
        var partner = PartnerTestData.ValidPartner();
        partner.SetTags([Guid.NewGuid()]);

        partner.SetTags(null);

        Assert.Empty(partner.Tags);
    }
}
