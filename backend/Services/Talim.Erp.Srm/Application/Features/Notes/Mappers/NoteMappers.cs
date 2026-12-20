using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Notes.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Notes.Mappers;

internal static class NoteMappers
{
    public static NoteDto ToDto(Note n, NoteReferenceNames names) => new(
        n.Id, n.Body,
        UserRef(n.AuthorUserId, names),
        PartnerRef(n.PartnerId, names), CampaignRef(n.CampaignId, names),
        ProjectRef(n.ProjectId, names), ContactRef(n.ContactId, names),
        TaskRef(n.TaskId, names),
        n.IsIncident,
        n.FollowUpRequired,
        // Passed through as resolved, including null while the flag above is true. The two answer different
        // questions — what the note recorded, and what exists now — and collapsing them here would be the
        // mapper deciding something the aggregate deliberately does not.
        names.FollowUpFor(n.Id),
        n.CreatedOnUtc, n.CreatedBy,
        // Retired tags included — a note reads back every tag it was written with.
        [.. n.TagIds.Select(id => new CatalogueRefDto(id.ToString(), names.NameFor(id)))],
        [.. names.AttachmentsFor(n.Id)]);

    public static NoteResponse ToResponse(NoteDto d) => new(
        d.Id, d.Body,
        Item(d.Author),
        Item(d.Partner), Item(d.Campaign), Item(d.Project), Item(d.Contact),
        Item(d.Task),
        d.IsIncident, d.FollowUpRequired, Item(d.FollowUp),
        d.CreatedOnUtc, d.CreatedBy, [.. d.Tags.Select(t => new CatalogueItemResponse(t.Id, t.Name))],
        [.. d.Documents.Select(a => new NoteAttachmentResponse(
            a.Id, a.Title, a.OriginalFileName, a.ContentType, a.SizeBytes,
            new CatalogueItemResponse(a.DocumentType.Id, a.DocumentType.Name)))]);

    public static NoteStatisticsResponse ToStatisticsResponse(NoteStatisticsDto d) => new(
        d.Total,
        d.Retracted,
        [.. d.ByOwnerKind.Select(b => new StatisticCountResponse(b.Id, b.Name, b.Count))]);

    // The five owner references are nullable in the schema but mutually exclusive and mandatory in the domain:
    // exactly one is ever non-null, so exactly one of these returns a reference and the other four return null.
    private static PartnerRefDto? PartnerRef(Guid? id, NoteReferenceNames names) =>
        id is { } v ? new PartnerRefDto(v, names.NameFor(v)) : null;

    private static CampaignRefDto? CampaignRef(Guid? id, NoteReferenceNames names) =>
        id is { } v ? new CampaignRefDto(v, names.NameFor(v)) : null;

    private static ProjectRefDto? ProjectRef(Guid? id, NoteReferenceNames names) =>
        id is { } v ? new ProjectRefDto(v, names.NameFor(v)) : null;

    private static ContactRefDto? ContactRef(Guid? id, NoteReferenceNames names) =>
        id is { } v ? new ContactRefDto(v, names.NameFor(v)) : null;

    private static TaskRefDto? TaskRef(Guid? id, NoteReferenceNames names) =>
        id is { } v ? new TaskRefDto(v, names.NameFor(v)) : null;

    /// <summary>The author, always present. <c>NameFor</c> falls back to the id when the mirror has no row, so
    /// this never has to decide what an unnameable user renders as.</summary>
    private static UserRefDto UserRef(Guid id, NoteReferenceNames names) => new(id, names.NameFor(id));

    private static PartnerRefResponse? Item(PartnerRefDto? r) => r is null ? null : new(r.Id, r.Name);

    private static CampaignRefResponse? Item(CampaignRefDto? r) => r is null ? null : new(r.Id, r.Name);

    private static ProjectRefResponse? Item(ProjectRefDto? r) => r is null ? null : new(r.Id, r.Name);

    private static ContactRefResponse? Item(ContactRefDto? r) => r is null ? null : new(r.Id, r.Name);

    private static TaskRefResponse? Item(TaskRefDto? r) => r is null ? null : new(r.Id, r.Name);

    private static NoteFollowUpResponse? Item(NoteFollowUpDto? r) =>
        r is null ? null : new(r.Id, r.Title, new CatalogueItemResponse(r.Status.Id, r.Status.Name));

    private static UserRefResponse Item(UserRefDto r) => new(r.Id, r.Name);
}
