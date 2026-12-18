using Talim.Erp.Srm.Domain.Documents.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Specifications;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// Document carries tags through the shared tag core. Unlike a note it is editable, so its tags are chosen at
/// upload and replaced in full afterwards — normalized and diffed like a contact's. These pin the wiring; the
/// rules themselves are <c>TagLinksTests</c>'.
/// </summary>
public class DocumentTagsTests
{
    private static Document NewDocument(IEnumerable<Guid>? tagIds = null) =>
        Document.Create(
            "Signed MoU",
            documentTypeId: Guid.NewGuid(),
            storageKey: "2026/07/ffffffffffffffffffffffffffffffff",
            originalFileName: "mou.pdf",
            contentType: "application/pdf",
            sizeBytes: 2048,
            uploadedByUserId: Guid.NewGuid(),
            partnerId: Guid.NewGuid(),
            tagIds: tagIds);

    private static DocumentsListSpecification Spec(IEnumerable<Guid>? tagIds) =>
        new(null, null, null, null, null, null, null, null, null, null, 1, 50, tagIds: tagIds);

    [Fact]
    public void A_document_uploaded_without_tags_has_none()
    {
        var document = NewDocument();

        Assert.Empty(document.Tags);
        Assert.Empty(document.TagIds);
    }

    [Fact]
    public void A_document_is_uploaded_with_its_tags_normalized()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        var document = NewDocument([a, b, a, Guid.Empty]);

        Assert.Equal([a, b], document.TagIds);
    }

    [Fact]
    public void SetTags_ReplacesTheWholeSet()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var document = NewDocument([first]);

        document.SetTags([second]);

        Assert.Equal([second], document.TagIds);
    }

    [Fact]
    public void SetTags_LeavesHeldLinksUntouched()
    {
        var kept = Guid.NewGuid();
        var document = NewDocument([kept]);
        var held = document.Tags.Single();

        document.SetTags([kept, Guid.NewGuid()]);

        Assert.Same(held, document.Tags.Single(t => t.TagId == kept));
    }

    [Fact]
    public void SetTags_WithNothing_ClearsThem()
    {
        var document = NewDocument([Guid.NewGuid()]);

        document.SetTags(null);

        Assert.Empty(document.Tags);
    }

    [Fact]
    public void The_list_filter_ANDs_the_tags()
    {
        var red = Guid.NewGuid();
        var blue = Guid.NewGuid();

        var spec = Spec([red, blue]);

        Assert.True(spec.IsSatisfiedBy(NewDocument([red, blue])));
        Assert.False(spec.IsSatisfiedBy(NewDocument([red])));
        Assert.True(Spec(null).IsSatisfiedBy(NewDocument()));
    }
}
