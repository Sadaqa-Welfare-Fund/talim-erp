using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Documents.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Documents.Mappers;

internal static class DocumentMappers
{
    /// <summary>
    /// Projects the aggregate into its DTO. <c>StorageKey</c> is not read here, and that is the whole point:
    /// the key never leaves the server, so there is no path for a client to hand back and therefore nothing for
    /// a download route to defend against.
    /// </summary>
    public static DocumentDto ToDto(Document d, DocumentReferenceNames names) => new(
        d.Id, d.Title, d.Description,
        TypeRef(d.DocumentTypeId, names),
        UserRef(d.UploadedByUserId, names),
        PartnerRef(d.PartnerId, names), CampaignRef(d.CampaignId, names),
        ProjectRef(d.ProjectId, names), ContactRef(d.ContactId, names),
        TaskRef(d.TaskId, names),
        d.OriginalFileName, d.ContentType, d.SizeBytes,
        d.CreatedOnUtc, d.CreatedBy, d.LastModifiedOnUtc, d.LastModifiedBy,
        // Retired tags included — a document reads back every tag it carries.
        [.. d.TagIds.Select(id => new CatalogueRefDto(id.ToString(), names.NameFor(id)))],
        [.. names.NotesFor(d.Id)]);

    public static DocumentResponse ToResponse(DocumentDto d) => new(
        d.Id, d.Title, d.Description,
        Item(d.DocumentType),
        Item(d.UploadedBy),
        Item(d.Partner), Item(d.Campaign), Item(d.Project), Item(d.Contact),
        Item(d.Task),
        d.OriginalFileName, d.ContentType, d.SizeBytes,
        d.CreatedOnUtc, d.CreatedBy, d.LastModifiedOnUtc, d.LastModifiedBy,
        [.. d.Tags.Select(t => new CatalogueItemResponse(t.Id, t.Name))],
        [.. d.Notes.Select(n => new DocumentNoteResponse(
            n.Id, n.Body, new UserRefResponse(n.Author.Id, n.Author.Name), n.CreatedOnUtc,
            [.. n.Tags.Select(t => new CatalogueItemResponse(t.Id, t.Name))]))]);

    public static DocumentStatisticsResponse ToStatisticsResponse(DocumentStatisticsDto d) => new(
        d.Total,
        d.Deleted,
        d.TotalSizeBytes,
        Buckets(d.ByType),
        Buckets(d.ByContentType),
        Buckets(d.ByOwnerKind));

    /// <summary>Order is carried through as given: the handler decided it — member order for the closed axis,
    /// count descending for the open ones — and re-sorting here would silently override that.</summary>
    private static IReadOnlyList<StatisticCountResponse> Buckets(IReadOnlyList<StatisticCountDto> buckets) =>
        [.. buckets.Select(b => new StatisticCountResponse(b.Id, b.Name, b.Count))];

    // The five owner references are nullable in the schema but mutually exclusive and mandatory in the domain:
    // exactly one is ever non-null, so exactly one of these returns a reference and the other four return null.
    private static PartnerRefDto? PartnerRef(Guid? id, DocumentReferenceNames names) =>
        id is { } v ? new PartnerRefDto(v, names.NameFor(v)) : null;

    private static CampaignRefDto? CampaignRef(Guid? id, DocumentReferenceNames names) =>
        id is { } v ? new CampaignRefDto(v, names.NameFor(v)) : null;

    private static ProjectRefDto? ProjectRef(Guid? id, DocumentReferenceNames names) =>
        id is { } v ? new ProjectRefDto(v, names.NameFor(v)) : null;

    private static ContactRefDto? ContactRef(Guid? id, DocumentReferenceNames names) =>
        id is { } v ? new ContactRefDto(v, names.NameFor(v)) : null;

    private static TaskRefDto? TaskRef(Guid? id, DocumentReferenceNames names) =>
        id is { } v ? new TaskRefDto(v, names.NameFor(v)) : null;

    /// <summary>The type, always present. Carried as a string id like every other catalogue reference in this
    /// module, so the response shape does not change when a catalogue moves between a SmartEnum and a table.</summary>
    private static CatalogueRefDto TypeRef(Guid id, DocumentReferenceNames names) =>
        new(id.ToString(), names.NameFor(id));

    /// <summary>The uploader, always present. <c>NameFor</c> falls back to the id when the mirror has no row, so
    /// this never has to decide what an unnameable user renders as.</summary>
    private static UserRefDto UserRef(Guid id, DocumentReferenceNames names) => new(id, names.NameFor(id));

    private static PartnerRefResponse? Item(PartnerRefDto? r) => r is null ? null : new(r.Id, r.Name);

    private static CampaignRefResponse? Item(CampaignRefDto? r) => r is null ? null : new(r.Id, r.Name);

    private static ProjectRefResponse? Item(ProjectRefDto? r) => r is null ? null : new(r.Id, r.Name);

    private static ContactRefResponse? Item(ContactRefDto? r) => r is null ? null : new(r.Id, r.Name);

    private static TaskRefResponse? Item(TaskRefDto? r) => r is null ? null : new(r.Id, r.Name);

    private static UserRefResponse Item(UserRefDto r) => new(r.Id, r.Name);

    private static CatalogueItemResponse Item(CatalogueRefDto r) => new(r.Id, r.Name);
}
