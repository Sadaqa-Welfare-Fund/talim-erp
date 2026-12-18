namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// Contact carries tags through the shared tag core, like TaskItem: full replace, normalized, diffed. These pin
/// the wiring — the rules themselves are <c>TagLinksTests</c>'.
/// </summary>
public class ContactTagsTests
{
    [Fact]
    public void NewContact_HasNoTags()
    {
        var contact = ContactTestData.ValidContact();

        Assert.Empty(contact.Tags);
        Assert.Empty(contact.TagIds);
    }

    [Fact]
    public void SetTags_ReplacesTheWholeSet()
    {
        var contact = ContactTestData.ValidContact();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        contact.SetTags([first]);
        contact.SetTags([second]);

        Assert.Equal([second], contact.TagIds);
    }

    [Fact]
    public void SetTags_DeDuplicatesAndDropsEmptyIds()
    {
        var contact = ContactTestData.ValidContact();
        var tagId = Guid.NewGuid();

        contact.SetTags([tagId, tagId, Guid.Empty]);

        Assert.Equal([tagId], contact.TagIds);
    }

    [Fact]
    public void SetTags_LeavesHeldLinksUntouched()
    {
        var contact = ContactTestData.ValidContact();
        var kept = Guid.NewGuid();
        contact.SetTags([kept]);
        var held = contact.Tags.Single();

        contact.SetTags([kept, Guid.NewGuid()]);

        Assert.Same(held, contact.Tags.Single(t => t.TagId == kept));
    }

    [Fact]
    public void SetTags_WithNothing_ClearsThem()
    {
        var contact = ContactTestData.ValidContact();
        contact.SetTags([Guid.NewGuid()]);

        contact.SetTags(null);

        Assert.Empty(contact.Tags);
    }
}
