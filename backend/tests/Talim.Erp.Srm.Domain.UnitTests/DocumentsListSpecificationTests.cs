using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Documents.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Specifications;

namespace Talim.Erp.Srm.Domain.UnitTests;

// The specification test this file's subject never had, while both its siblings — notes and tasks — have
// carried one all along. Its absence is why the owner filters could AND across kinds unnoticed: nothing here
// named two of them in one request, so the conjunction was never asked a question it could fail.
//
// Every reference filter is over a scalar column — a document has one type, one uploader and exactly one owner
// — so the ids within a filter OR, and the owner filters OR across kinds too. There is no link table on this
// aggregate, so the AND case TasksListSpecification carries for tags has no counterpart.
//
// Evaluated in memory: this proves the filter's meaning, not its SQL translation. Translation is covered by
// DocumentPersistenceTests against a real database, on the same division of labour the notes tests document.
public class DocumentsListSpecificationTests
{
    private static Document Document_(
        string title,
        Guid? documentTypeId = null,
        Guid? uploadedByUserId = null,
        Guid? partnerId = null,
        Guid? campaignId = null,
        Guid? projectId = null,
        Guid? contactId = null,
        Guid? taskId = null) =>
        // A document names exactly one owner, so a fixture that names none still needs one. A partner stands in
        // where the case under test is about something else — a fresh id each time, so it matches no filter.
        Document.Create(
            title,
            documentTypeId ?? Guid.NewGuid(),
            storageKey: $"srm/documents/{Guid.NewGuid():N}",
            originalFileName: "mou.pdf",
            contentType: "application/pdf",
            sizeBytes: 1024,
            uploadedByUserId: uploadedByUserId ?? Guid.NewGuid(),
            description: null,
            partnerId: partnerId
                ?? (campaignId is null && projectId is null && contactId is null && taskId is null
                    ? Guid.NewGuid()
                    : null),
            campaignId: campaignId,
            projectId: projectId,
            contactId: contactId,
            taskId: taskId);

    private static List<string> Apply(DocumentsListSpecification spec, params Document[] source) =>
        spec.Evaluate(source).Select(d => d.Title).ToList();

    private static DocumentsListSpecification Spec(
        string? search = null,
        Guid[]? documentTypeIds = null,
        Guid[]? uploadedByUserIds = null,
        Guid[]? partnerIds = null,
        Guid[]? campaignIds = null,
        Guid[]? projectIds = null,
        Guid[]? contactIds = null,
        Guid[]? taskIds = null,
        int pageNumber = 1,
        int pageSize = 50) =>
        new(search, documentTypeIds, uploadedByUserIds, partnerIds, campaignIds, projectIds, contactIds, taskIds,
            createdFrom: null, createdTo: null, pageNumber, pageSize);

    // ── Ids within one filter OR ──────────────────────────────────────────────

    [Fact]
    public void OwnerFilter_TwoIdsOfOneKind_ReturnsDocumentsOfEither()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var onFirst = Document_("on-first", partnerId: first);
        var onSecond = Document_("on-second", partnerId: second);
        var elsewhere = Document_("elsewhere");

        var result = Apply(Spec(partnerIds: [first, second]), onFirst, onSecond, elsewhere);

        Assert.Equal(["on-first", "on-second"], result.Order());
    }

    [Fact]
    public void UploaderFilter_TwoIds_ReturnsDocumentsOfEither()
    {
        var amina = Guid.NewGuid();
        var joseph = Guid.NewGuid();
        var hers = Document_("hers", uploadedByUserId: amina);
        var his = Document_("his", uploadedByUserId: joseph);
        var theirs = Document_("theirs");

        var result = Apply(Spec(uploadedByUserIds: [amina, joseph]), hers, his, theirs);

        Assert.Equal(["hers", "his"], result.Order());
    }

    // ── Owner kinds OR across each other ──────────────────────────────────────

    /// <summary>The defect this file was added for. A document names exactly one owner, so ANDing a partner
    /// filter with a project filter asks for a row with two — unsatisfiable, and empty for any data.</summary>
    [Fact]
    public void OwnerFilter_TwoKinds_ReturnsTheUnion()
    {
        var partner = Guid.NewGuid();
        var project = Guid.NewGuid();
        var onPartner = Document_("on-partner", partnerId: partner);
        var onProject = Document_("on-project", projectId: project);
        var elsewhere = Document_("elsewhere");

        var result = Apply(Spec(partnerIds: [partner], projectIds: [project]), onPartner, onProject, elsewhere);

        Assert.Equal(["on-partner", "on-project"], result.Order());
    }

    [Fact]
    public void OwnerFilter_ThreeKinds_WidenTheSameWay()
    {
        var partner = Guid.NewGuid();
        var contact = Guid.NewGuid();
        var task = Guid.NewGuid();
        var onPartner = Document_("on-partner", partnerId: partner);
        var onContact = Document_("on-contact", contactId: contact);
        var onTask = Document_("on-task", taskId: task);
        var onCampaign = Document_("on-campaign", campaignId: Guid.NewGuid());

        var result = Apply(
            Spec(partnerIds: [partner], contactIds: [contact], taskIds: [task]),
            onPartner, onContact, onTask, onCampaign);

        Assert.Equal(["on-contact", "on-partner", "on-task"], result.Order());
    }

    /// <summary>The regression guard for every request that exists today: naming one kind answers exactly as it
    /// did before the kinds widened across each other.</summary>
    [Fact]
    public void OwnerFilter_OneKindAlone_IsUnchanged()
    {
        var partner = Guid.NewGuid();
        var onPartner = Document_("on-partner", partnerId: partner);
        var onProject = Document_("on-project", projectId: Guid.NewGuid());
        var elsewhere = Document_("elsewhere");

        var result = Apply(Spec(partnerIds: [partner]), onPartner, onProject, elsewhere);

        Assert.Equal(["on-partner"], result);
    }

    // ── Everything else still narrows ─────────────────────────────────────────

    /// <summary>The owner group ORs internally and ANDs with the filters around it. A type filter beside two
    /// owner kinds narrows the union rather than joining it.</summary>
    [Fact]
    public void ATypeFilter_NarrowsTheWidenedOwnerGroup()
    {
        var partner = Guid.NewGuid();
        var project = Guid.NewGuid();
        var mou = Guid.NewGuid();
        var wantedOnPartner = Document_("wanted-on-partner", documentTypeId: mou, partnerId: partner);
        var wantedOnProject = Document_("wanted-on-project", documentTypeId: mou, projectId: project);
        var otherTypeOnPartner = Document_("other-type", partnerId: partner);

        var result = Apply(
            Spec(documentTypeIds: [mou], partnerIds: [partner], projectIds: [project]),
            wantedOnPartner, wantedOnProject, otherTypeOnPartner);

        Assert.Equal(["wanted-on-partner", "wanted-on-project"], result.Order());
    }

    [Fact]
    public void AnUploaderFilter_NarrowsTheWidenedOwnerGroup()
    {
        var partner = Guid.NewGuid();
        var task = Guid.NewGuid();
        var amina = Guid.NewGuid();
        var hersOnPartner = Document_("hers-on-partner", uploadedByUserId: amina, partnerId: partner);
        var hersOnTask = Document_("hers-on-task", uploadedByUserId: amina, taskId: task);
        var hisOnPartner = Document_("his-on-partner", partnerId: partner);

        var result = Apply(
            Spec(uploadedByUserIds: [amina], partnerIds: [partner], taskIds: [task]),
            hersOnPartner, hersOnTask, hisOnPartner);

        Assert.Equal(["hers-on-partner", "hers-on-task"], result.Order());
    }

    // ── Absent and empty ──────────────────────────────────────────────────────

    [Fact]
    public void NoOwnerFilter_DoesNotRestrict()
    {
        var onPartner = Document_("on-partner");
        var onProject = Document_("on-project", projectId: Guid.NewGuid());

        Assert.Equal(2, Apply(Spec(), onPartner, onProject).Count);
    }

    /// <summary>A kind carrying only empty ids is a kind the caller did not name: it must neither widen the
    /// result nor, having been mentioned, empty it.</summary>
    [Fact]
    public void AnOwnerFilterOfEmptyIds_IsAnAbsentFilter()
    {
        var partner = Guid.NewGuid();
        var onPartner = Document_("on-partner", partnerId: partner);
        var onProject = Document_("on-project", projectId: Guid.NewGuid());

        var result = Apply(Spec(partnerIds: [partner], projectIds: [Guid.Empty]), onPartner, onProject);

        Assert.Equal(["on-partner"], result);
    }

    [Fact]
    public void SearchMatchesTitle_CaseInsensitively()
    {
        var wanted = Document_("Signed MoU");
        var other = Document_("Registration certificate");

        Assert.Equal(["Signed MoU"], Apply(Spec(search: "signed"), wanted, other));
    }
}
