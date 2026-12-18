using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Documents.Mappers;

/// <summary>Resolves a document's references — its type, its uploader, and whichever of partner, campaign,
/// project, contact or task it is filed against — to their names, one lookup per reference for the whole page.
/// Only the owner references some row in the page actually carries are queried: a document has exactly one
/// owner, so four of the five lookups are skipped entirely for any page whose rows all hang off the same kind of
/// owner. The uploader is resolved through a cross-module seam rather than a repository, this module having no
/// table to read users from.</summary>
public sealed class DocumentReferenceNameResolver(
    IUserDisplayNameDirectory users,
    IDocumentTypeRepository documentTypes,
    IPartnerRepository partners,
    ICampaignRepository campaigns,
    IProjectRepository projects,
    IContactRepository contacts,
    ITaskRepository tasks,
    ITagRepository tagRepository,
    INoteRepository noteRepository)
    : IDocumentReferenceNameResolver
{
    public Task<DocumentReferenceNames> ResolveForListAsync(
        IEnumerable<Document> documents, bool includeNotes, CancellationToken ct) =>
        Build(documents, includeNotes, ct);

    public Task<DocumentReferenceNames> ResolveAsync(Document document, bool includeNotes, CancellationToken ct) =>
        Build([document], includeNotes, ct);

    private async Task<DocumentReferenceNames> Build(
        IEnumerable<Document> documents, bool includeNotes, CancellationToken ct)
    {
        var list = documents.ToList();
        if (list.Count == 0)
        {
            return DocumentReferenceNames.Empty;
        }

        // The owner references are mutually exclusive: skipping the empty ones is not a micro-optimisation, it
        // is four queries a typical page never issues.
        var partnerIds = Ids(list, d => d.PartnerId);
        var campaignIds = Ids(list, d => d.CampaignId);
        var projectIds = Ids(list, d => d.ProjectId);
        var contactIds = Ids(list, d => d.ContactId);
        var taskIds = Ids(list, d => d.TaskId);

        var ptrs = partnerIds.Count == 0 ? [] : await partners.ListByIdsAsync(partnerIds, ct);
        var cmps = campaignIds.Count == 0 ? [] : await campaigns.ListByIdsAsync(campaignIds, ct);
        var prjs = projectIds.Count == 0 ? [] : await projects.ListByIdsAsync(projectIds, ct);
        var ctcs = contactIds.Count == 0 ? [] : await contacts.ListByIdsAsync(contactIds, ct);
        var tsks = taskIds.Count == 0 ? [] : await tasks.ListByIdsAsync(taskIds, ct);

        // One lookup for every tag on the page, retired included — a document still reads back the name of a tag it
        // carries. Skipped when no row carries one. Tag ids come from their own table, so they fold into the same
        // map as the owners without colliding.
        // The notes these documents are on: one lookup for the page, only for a caller who may read notes.
        // Their authors and tags fold into the two lookups below rather than adding two more.
        IReadOnlyList<Note> notes = includeNotes
            ? await noteRepository.ListByDocumentIdsAsync([.. list.Select(d => d.Id).Distinct()], ct)
            : [];

        var tagIds = list.SelectMany(d => d.TagIds).Concat(notes.SelectMany(n => n.TagIds)).Distinct().ToList();
        var tgs = tagIds.Count == 0 ? [] : await tagRepository.ListByIdsAsync(tagIds, ct);

        // The type is required on every document, so this lookup always has work. Not filtered by IsActive: a
        // document filed under a since-retired type must still read back naming it.
        var typeIds = list.Select(d => d.DocumentTypeId).Distinct().ToList();
        var types = await documentTypes.ListByIdsAsync(typeIds, ct);

        // The uploader is required too. The seam does not filter by active state — a document uploaded by
        // somebody who has since left still reads with their name, which is the point of keeping the record.
        var userIds = list.Select(d => d.UploadedByUserId).Concat(notes.Select(n => n.AuthorUserId)).Distinct().ToList();
        var userNames = await users.GetDisplayNamesAsync(userIds, ct);

        var names = DocumentReferenceNames.From(
            userNames.Select(pair => (pair.Key, pair.Value)),
            types.Select(t => (t.Id, t.Name)),
            ptrs.Select(p => (p.Id, p.Name)),
            cmps.Select(c => (c.Id, c.Name)),
            // A project and a task both label themselves with `Title` rather than `Name`. The other references
            // use `Name`, so the accessor is not uniform here and the two exceptions are worth reading together
            // rather than discovering one at a time.
            prjs.Select(p => (p.Id, p.Title)),
            ctcs.Select(c => (c.Id, c.Name)),
            tsks.Select(t => (t.Id, t.Title)),
            tgs.Select(t => (t.Id, t.Name)));

        if (notes.Count == 0)
        {
            return names;
        }

        // Repository order (newest first) is kept per document. A note attached to two documents on the page is
        // listed under both.
        var pageIds = list.Select(d => d.Id).ToHashSet();
        return names.WithNotes(notes.SelectMany(n => n.DocumentIds
            .Where(pageIds.Contains)
            .Select(documentId => (documentId, new DocumentNoteDto(
                n.Id, n.Body,
                new UserRefDto(n.AuthorUserId, names.NameFor(n.AuthorUserId)),
                n.CreatedOnUtc,
                [.. n.TagIds.Select(id => new CatalogueRefDto(id.ToString(), names.NameFor(id)))])))));
    }

    private static List<Guid> Ids(IEnumerable<Document> documents, Func<Document, Guid?> select) =>
        documents.Select(select).Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();
}
