using System.Reflection;
using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.Srm.Domain.Documents.Aggregates;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// Most of what this aggregate guarantees is what it refuses: no document without a title, none filed against
/// nothing, none against two things at once — and, once it exists, no way at all to change what file it is.
/// </summary>
public class DocumentTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 29, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A document must name exactly one owner, so a test that is not *about* the owner still has to
    /// supply one. A partner is the cheapest to state — it is the root of the chain the others hang from.</summary>
    private static Guid Owner => Guid.NewGuid();

    private static Document Create(
        string title = "Signed MoU",
        string? description = null,
        Guid? partnerId = null,
        Guid? campaignId = null,
        Guid? projectId = null,
        Guid? contactId = null,
        Guid? taskId = null,
        long sizeBytes = 2048)
    {
        var noOwnerNamed = partnerId is null && campaignId is null && projectId is null
            && contactId is null && taskId is null;

        return Document.Create(
            title,
            documentTypeId: Guid.NewGuid(),
            storageKey: "2026/07/ffffffffffffffffffffffffffffffff",
            originalFileName: "mou.pdf",
            contentType: "application/pdf",
            sizeBytes: sizeBytes,
            uploadedByUserId: Guid.NewGuid(),
            description: description,
            partnerId: noOwnerNamed ? Owner : partnerId,
            campaignId: campaignId,
            projectId: projectId,
            contactId: contactId,
            taskId: taskId);
    }

    // ── The required core ─────────────────────────────────────────────────────

    [Fact]
    public void Create_KeepsWhatItWasGiven()
    {
        var document = Create();

        Assert.Equal("Signed MoU", document.Title);
        Assert.Equal("mou.pdf", document.OriginalFileName);
        Assert.Equal("application/pdf", document.ContentType);
        Assert.Equal(2048, document.SizeBytes);
        Assert.NotEqual(Guid.Empty, document.Id);
    }

    [Fact]
    public void Create_TrimsTheTitle()
    {
        Assert.Equal("Signed MoU", Create(title: "  Signed MoU  ").Title);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_RefusesABlankTitle(string title)
    {
        Assert.ThrowsAny<ArgumentException>(() => Create(title: title));
    }

    [Fact]
    public void Create_RefusesATitleLongerThanTheBound()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(title: new string('a', Document.MaxTitleLength + 1)));
    }

    /// <summary>The bound itself is legal — the guard rejects what is past it, not what reaches it.</summary>
    [Fact]
    public void Create_AcceptsATitleExactlyAtTheBound()
    {
        Assert.Equal(Document.MaxTitleLength, Create(title: new string('a', Document.MaxTitleLength)).Title.Length);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_NormalisesABlankDescriptionToAbsent(string? description)
    {
        Assert.Null(Create(description: description).Description);
    }

    [Fact]
    public void Create_TrimsTheDescription()
    {
        Assert.Equal("Countersigned.", Create(description: "  Countersigned.  ").Description);
    }

    [Fact]
    public void Create_RefusesAnEmptyFile()
    {
        Assert.ThrowsAny<ArgumentException>(() => Create(sizeBytes: 0));
    }

    [Fact]
    public void Create_RefusesAnEmptyUploader()
    {
        Assert.Throws<ArgumentException>(() => Document.Create(
            "Signed MoU", Guid.NewGuid(), "2026/07/key", "mou.pdf", "application/pdf",
            sizeBytes: 1, uploadedByUserId: Guid.Empty, partnerId: Guid.NewGuid()));
    }

    [Fact]
    public void Create_RefusesAnEmptyDocumentType()
    {
        Assert.Throws<ArgumentException>(() => Document.Create(
            "Signed MoU", Guid.Empty, "2026/07/key", "mou.pdf", "application/pdf",
            sizeBytes: 1, uploadedByUserId: Guid.NewGuid(), partnerId: Guid.NewGuid()));
    }

    // ── The exactly-one-owner rule ────────────────────────────────────────────

    [Theory]
    [InlineData("partner")]
    [InlineData("campaign")]
    [InlineData("project")]
    [InlineData("contact")]
    [InlineData("task")]
    public void Create_AcceptsAnyOneOwnerAndKeepsOnlyThatOne(string which)
    {
        var id = Guid.NewGuid();

        var document = Create(
            partnerId: which == "partner" ? id : null,
            campaignId: which == "campaign" ? id : null,
            projectId: which == "project" ? id : null,
            contactId: which == "contact" ? id : null,
            taskId: which == "task" ? id : null);

        var set = new[]
        {
            document.PartnerId, document.CampaignId, document.ProjectId, document.ContactId, document.TaskId,
        };

        Assert.Single(set, o => o is not null);
        Assert.Contains(id, set);
    }

    [Fact]
    public void Create_RefusesNoOwnerAtAll()
    {
        var exception = Assert.Throws<BusinessRuleViolationException>(() => Document.Create(
            "Signed MoU", Guid.NewGuid(), "2026/07/key", "mou.pdf", "application/pdf",
            sizeBytes: 1, uploadedByUserId: Guid.NewGuid()));

        // Nothing was supplied, so the message names what was expected instead.
        Assert.Contains("exactly one owner", exception.Message);
    }

    [Fact]
    public void Create_RefusesTwoOwners()
    {
        var exception = Assert.Throws<BusinessRuleViolationException>(() =>
            Create(partnerId: Guid.NewGuid(), campaignId: Guid.NewGuid()));

        Assert.Contains("PartnerId", exception.Message);
        Assert.Contains("CampaignId", exception.Message);
    }

    /// <summary>An empty id is not a reference, so a payload of only empty ids names no owner at all.</summary>
    [Fact]
    public void Create_RefusesAPayloadOfOnlyEmptyIds()
    {
        Assert.Throws<BusinessRuleViolationException>(() =>
            Create(partnerId: Guid.Empty, taskId: Guid.Empty));
    }

    [Fact]
    public void Create_TreatsAnEmptyIdBesideARealOwnerAsAbsent()
    {
        var projectId = Guid.NewGuid();

        var document = Create(projectId: projectId, taskId: Guid.Empty);

        Assert.Equal(projectId, document.ProjectId);
        Assert.Null(document.TaskId);
    }

    // ── The file is frozen; only the describing fields move ───────────────────

    [Fact]
    public void UpdateMetadata_ReplacesTheDescribingFields()
    {
        var document = Create();
        var newType = Guid.NewGuid();

        document.UpdateMetadata("  Countersigned MoU  ", "  Final.  ", newType);

        Assert.Equal("Countersigned MoU", document.Title);
        Assert.Equal("Final.", document.Description);
        Assert.Equal(newType, document.DocumentTypeId);
    }

    [Fact]
    public void UpdateMetadata_LeavesTheFileAndTheOwnerUntouched()
    {
        var partnerId = Guid.NewGuid();
        var document = Create(partnerId: partnerId);
        var (key, name, type, size) =
            (document.StorageKey, document.OriginalFileName, document.ContentType, document.SizeBytes);

        document.UpdateMetadata("Renamed", "Rewritten", Guid.NewGuid());

        Assert.Equal(key, document.StorageKey);
        Assert.Equal(name, document.OriginalFileName);
        Assert.Equal(type, document.ContentType);
        Assert.Equal(size, document.SizeBytes);
        Assert.Equal(partnerId, document.PartnerId);
    }

    [Fact]
    public void UpdateMetadata_RefusesABlankTitle()
    {
        var document = Create();

        Assert.ThrowsAny<ArgumentException>(() => document.UpdateMetadata("   ", null, Guid.NewGuid()));
    }

    [Fact]
    public void UpdateMetadata_RefusesAnEmptyDocumentType()
    {
        var document = Create();

        Assert.Throws<ArgumentException>(() => document.UpdateMetadata("Renamed", null, Guid.Empty));
    }

    /// <summary>
    /// The immutability claim, asserted rather than assumed. Without this the guarantee lives only as an absence
    /// — nobody wrote a setter — and adding one later would break nothing. Reflection is the only way to make
    /// "there is no way to do X" fail a test.
    /// </summary>
    [Fact]
    public void ADocument_HasNoWayToChangeWhatFileItIs()
    {
        var frozen = new[]
        {
            nameof(Document.StorageKey), nameof(Document.OriginalFileName), nameof(Document.ContentType),
            nameof(Document.SizeBytes), nameof(Document.UploadedByUserId),
            nameof(Document.PartnerId), nameof(Document.CampaignId), nameof(Document.ProjectId),
            nameof(Document.ContactId), nameof(Document.TaskId),
        };

        foreach (var name in frozen)
        {
            var property = typeof(Document).GetProperty(name);

            Assert.NotNull(property);
            Assert.False(property.SetMethod?.IsPublic ?? false, $"{name} has a public setter.");
        }

        // And no method beyond the three the aggregate declares can be reached to mutate it — SetTags is a
        // describing field, like UpdateMetadata, and touches nothing about the file. IsSpecialName drops the
        // property getters, which are methods too.
        var mutators = typeof(Document)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(m => m.DeclaringType == typeof(Document) && !m.IsSpecialName)
            .Select(m => m.Name)
            .OrderBy(n => n)
            .ToList();

        Assert.Equal(["Delete", "SetTags", "UpdateMetadata"], mutators);
    }

    // ── Removal ───────────────────────────────────────────────────────────────

    [Fact]
    public void Create_ProducesALiveDocument()
    {
        var document = Create();

        Assert.False(document.IsDeleted);
        Assert.Null(document.DeletedOnUtc);
        Assert.Null(document.DeletedBy);
    }

    [Fact]
    public void Delete_MarksItWithWhenAndByWhom()
    {
        var document = Create();

        document.Delete("remover", Now);

        Assert.True(document.IsDeleted);
        Assert.Equal(Now, document.DeletedOnUtc);
        Assert.Equal("remover", document.DeletedBy);
    }

    /// <summary>Removing twice leaves the first removal's record alone — the caller does not have to check
    /// first, and a retry cannot rewrite who removed it or when.</summary>
    [Fact]
    public void Delete_IsIdempotent()
    {
        var document = Create();
        document.Delete("first", Now);

        document.Delete("second", Now.AddDays(1));

        Assert.Equal(Now, document.DeletedOnUtc);
        Assert.Equal("first", document.DeletedBy);
    }

    /// <summary>Removal does not touch the storage key: the bytes are deleted afterwards, by a post-commit
    /// action that needs the key to still be there to find them.</summary>
    [Fact]
    public void Delete_LeavesTheStorageKeyReadable()
    {
        var document = Create();
        var key = document.StorageKey;

        document.Delete("remover", Now);

        Assert.Equal(key, document.StorageKey);
    }
}
