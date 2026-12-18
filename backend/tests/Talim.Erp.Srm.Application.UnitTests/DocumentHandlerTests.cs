using System.Text;
using Ardalis.Result;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Storage;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Documents.Commands.UploadDocument;
using Talim.Erp.Srm.Application.Features.Documents.Mappers;
using Talim.Erp.Srm.Domain.Documents.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The document write side: every reference the payload names is verified before anything durable happens, the
/// file's type is decided by its bytes rather than by what the caller claimed, and a write that fails after the
/// bytes are stored takes them with it.
/// </summary>
public class DocumentHandlerTests
{
    private readonly Mock<IDocumentRepository> _repository = new();
    private readonly Mock<IFileStorageService> _storage = new();
    private readonly Mock<IUserDirectory> _users = new();
    private readonly Mock<IDocumentTypeRepository> _documentTypes = new();
    private readonly Mock<IPartnerRepository> _partners = new();
    private readonly Mock<ICampaignRepository> _campaigns = new();
    private readonly Mock<IProjectRepository> _projects = new();
    private readonly Mock<IContactRepository> _contacts = new();
    private readonly Mock<ITaskRepository> _tasks = new();
    private readonly Mock<IDocumentReferenceNameResolver> _names = new();

    private readonly Guid _uploaderId = Guid.NewGuid();
    private readonly Guid _documentTypeId = Guid.NewGuid();

    private const string StorageKey = "2026/07/ffffffffffffffffffffffffffffffff";

    private static readonly byte[] PdfBytes = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34, 0x0A];

    public DocumentHandlerTests()
    {
        // The happy path by default; each test spoils exactly the reference it is about.
        _users.Setup(d => d.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _documentTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _partners.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // The other four owners answer through a by-ids read. Left returning nothing — an unstubbed one would
        // return null and crash the handler on .Count, which says nothing about the code under test. A test that
        // wants one of these found stubs it; the happy paths below attach a partner, which the stub above
        // already reports as existing.
        _campaigns.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _projects.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _contacts.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _tasks.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        _storage.Setup(s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(StorageKey);
        _names.Setup(r => r.ResolveAsync(It.IsAny<Document>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(DocumentReferenceNames.Empty);
        _repository.Setup(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Document d, CancellationToken _) => d);
    }

    private UploadDocumentCommandHandler Handler() => new(
        _repository.Object, _storage.Object, _users.Object, _documentTypes.Object,
        _partners.Object, _campaigns.Object, _projects.Object, _contacts.Object, _tasks.Object,
        _names.Object, Mock.Of<ITagRepository>());

    private UploadDocumentCommand Command(
        byte[]? content = null,
        string fileName = "mou.pdf",
        Guid? uploadedByUserId = null,
        Guid? documentTypeId = null,
        Guid? partnerId = null,
        Guid? campaignId = null,
        Guid? projectId = null,
        Guid? contactId = null,
        Guid? taskId = null)
    {
        var bytes = content ?? PdfBytes;
        var noOwnerNamed = partnerId is null && campaignId is null && projectId is null
            && contactId is null && taskId is null;

        return new UploadDocumentCommand(
            new MemoryStream(bytes),
            fileName,
            bytes.Length,
            "Signed MoU",
            documentTypeId ?? _documentTypeId,
            uploadedByUserId ?? _uploaderId,
            "Countersigned.",
            noOwnerNamed ? Guid.NewGuid() : partnerId,
            campaignId, projectId, contactId, taskId);
    }

    // ── Reference verification, each naming its own field ─────────────────────

    [Fact]
    public async Task Upload_WritesTheDocument()
    {
        Document? saved = null;
        _repository.Setup(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .Callback((Document d, CancellationToken _) => saved = d)
            .ReturnsAsync((Document d, CancellationToken _) => d);

        var result = await Handler().Handle(Command(), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.NotNull(saved);
        Assert.Equal("Signed MoU", saved.Title);
        Assert.Equal(_uploaderId, saved.UploadedByUserId);
        Assert.Equal(StorageKey, saved.StorageKey);
    }

    [Fact]
    public async Task Upload_RejectsAnUploaderWhoIsNotAnActiveUser()
    {
        _users.Setup(d => d.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await Handler().Handle(Command(), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Equal(
            nameof(UploadDocumentCommand.UploadedByUserId),
            Assert.Single(result.ValidationErrors).Identifier);
        _storage.Verify(
            s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Upload_RejectsAnUnknownDocumentType()
    {
        _documentTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await Handler().Handle(Command(), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Equal(
            nameof(UploadDocumentCommand.DocumentTypeId),
            Assert.Single(result.ValidationErrors).Identifier);
    }

    /// <summary>
    /// Every owner branch, in one case each. Written as a theory rather than five facts because the five
    /// branches in <c>VerifyOwnerAsync</c> are near-identical copies, and per-owner facts are exactly the shape
    /// that leaves one of them uncovered when a sixth owner arrives — a case has to be added here, or the
    /// enumeration and the switches below stop compiling.
    /// <para>
    /// <strong>The repository assertions are the point, not decoration.</strong> A rejection alone cannot tell a
    /// correct branch from one that queries the wrong repository: every by-ids stub returns empty by default, so
    /// a project branch that asked <c>_campaigns</c> would still find nothing, still reject, and still name the
    /// project — passing a test that only looked at the status and the identifier. Naming which repository was
    /// asked, and which four were not, is what makes that copy/paste fail here.
    /// </para>
    /// <para>
    /// The storage assertion rides along because it costs nothing and pins the ordering for every owner rather
    /// than for the partner alone, which is all <c>Upload_StoresNothingWhenAReferenceIsUnknown</c> covers: no
    /// reference failure, whichever owner it names, may leave bytes behind.
    /// </para></summary>
    [Theory]
    [InlineData(OwnerKind.Partner)]
    [InlineData(OwnerKind.Campaign)]
    [InlineData(OwnerKind.Project)]
    [InlineData(OwnerKind.Contact)]
    [InlineData(OwnerKind.Task)]
    public async Task Upload_RejectsAnUnknownOwner_NamingItAndAskingOnlyItsRepository(OwnerKind owner)
    {
        // The partner read is the one stubbed true by default, so this is the only owner that has to be spoiled;
        // the other four already answer "not found" with the empty list the constructor sets.
        _partners.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await Handler().Handle(CommandFor(owner, Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Equal(IdentifierFor(owner), Assert.Single(result.ValidationErrors).Identifier);
        _repository.Verify(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()), Times.Never);
        _storage.Verify(
            s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        VerifyOnlyOwnerRepositoryWasAsked(owner);
    }

    /// <summary>The five owners a document can name. Exists so the theory above is exhaustive by construction.</summary>
    public enum OwnerKind
    {
        Partner,
        Campaign,
        Project,
        Contact,
        Task,
    }

    private UploadDocumentCommand CommandFor(OwnerKind owner, Guid id) => owner switch
    {
        OwnerKind.Partner => Command(partnerId: id),
        OwnerKind.Campaign => Command(campaignId: id),
        OwnerKind.Project => Command(projectId: id),
        OwnerKind.Contact => Command(contactId: id),
        OwnerKind.Task => Command(taskId: id),
        _ => throw new ArgumentOutOfRangeException(nameof(owner)),
    };

    private static string IdentifierFor(OwnerKind owner) => owner switch
    {
        OwnerKind.Partner => nameof(UploadDocumentCommand.PartnerId),
        OwnerKind.Campaign => nameof(UploadDocumentCommand.CampaignId),
        OwnerKind.Project => nameof(UploadDocumentCommand.ProjectId),
        OwnerKind.Contact => nameof(UploadDocumentCommand.ContactId),
        OwnerKind.Task => nameof(UploadDocumentCommand.TaskId),
        _ => throw new ArgumentOutOfRangeException(nameof(owner)),
    };

    /// <summary>
    /// The named owner's repository is asked exactly once and the other four are never asked. The second half is
    /// what catches a branch reading the wrong repository; the first half is what catches one that reads none —
    /// a check dropped in a merge would leave the document accepted, but a check silently satisfied by somebody
    /// else's repository would not show up in the status at all.
    /// </summary>
    private void VerifyOnlyOwnerRepositoryWasAsked(OwnerKind owner)
    {
        _partners.Verify(
            r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            owner == OwnerKind.Partner ? Times.Once() : Times.Never());
        _campaigns.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()),
            owner == OwnerKind.Campaign ? Times.Once() : Times.Never());
        _projects.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()),
            owner == OwnerKind.Project ? Times.Once() : Times.Never());
        _contacts.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()),
            owner == OwnerKind.Contact ? Times.Once() : Times.Never());
        _tasks.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()),
            owner == OwnerKind.Task ? Times.Once() : Times.Never());
    }

    /// <summary>
    /// Order matters, and this is what pins it: everything that can be checked without consequence is checked
    /// before the first irreversible step. A reference failure must never leave bytes behind.
    /// </summary>
    [Fact]
    public async Task Upload_StoresNothingWhenAReferenceIsUnknown()
    {
        _partners.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        await Handler().Handle(Command(partnerId: Guid.NewGuid()), CancellationToken.None);

        _storage.Verify(
            s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── The bytes decide the type ─────────────────────────────────────────────

    /// <summary>
    /// The command carries no declared content type — there is no parameter for one. This asserts the
    /// consequence: what reaches storage, and what the row records, is what the bytes are.
    /// </summary>
    [Fact]
    public async Task Upload_StoresTheSniffedTypeRegardlessOfTheFileName()
    {
        Document? saved = null;
        _repository.Setup(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .Callback((Document d, CancellationToken _) => saved = d)
            .ReturnsAsync((Document d, CancellationToken _) => d);

        // A PDF wearing a .png name.
        await Handler().Handle(Command(fileName: "definitely-an-image.png"), CancellationToken.None);

        Assert.Equal("application/pdf", saved!.ContentType);
        _storage.Verify(
            s => s.UploadAsync(It.IsAny<Stream>(), "application/pdf", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Upload_RejectsAFileWhoseBytesAreNotRecognised()
    {
        var result = await Handler().Handle(
            Command(content: Encoding.UTF8.GetBytes("not a document"), fileName: "notes.txt"),
            CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Equal(nameof(UploadDocumentCommand.Content), Assert.Single(result.ValidationErrors).Identifier);
        _storage.Verify(
            s => s.UploadAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── The compensating delete ───────────────────────────────────────────────

    /// <summary>
    /// The bytes are durable before the row is staged, so a staging failure would otherwise leave content
    /// nothing references. The handler deletes and rethrows — the rethrow matters as much as the delete, because
    /// it is what rolls the ambient transaction back rather than reporting a success that did not happen.
    /// </summary>
    [Fact]
    public async Task Upload_DeletesTheStoredBytesWhenStagingTheRowThrows()
    {
        _repository.Setup(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("staging failed"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Handler().Handle(Command(), CancellationToken.None).AsTask());

        _storage.Verify(s => s.DeleteAsync(StorageKey, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Upload_DoesNotDeleteAnythingOnTheHappyPath()
    {
        await Handler().Handle(Command(), CancellationToken.None);

        _storage.Verify(s => s.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
