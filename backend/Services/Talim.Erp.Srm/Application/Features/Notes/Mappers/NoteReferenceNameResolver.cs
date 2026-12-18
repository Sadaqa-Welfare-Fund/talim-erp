using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Notes.Mappers;

/// <summary>Resolves a note's references — its author, and whichever of partner, campaign, project, contact or
/// task it hangs off — to their names, one lookup per reference for the whole page. Only the owner references
/// some row in the page actually carries are queried: a note has exactly one owner, so four of the five lookups
/// are skipped entirely for any page whose rows all hang off the same kind of owner. The author is resolved through a cross-module seam rather than a repository,
/// this module having no table to read users from.</summary>
public sealed class NoteReferenceNameResolver(
    IUserDisplayNameDirectory users,
    IPartnerRepository partners,
    ICampaignRepository campaigns,
    IProjectRepository projects,
    IContactRepository contacts,
    ITaskRepository tasks,
    ITagRepository tagRepository,
    IDocumentRepository documents,
    IDocumentTypeRepository documentTypes)
    : INoteReferenceNameResolver
{
    public Task<NoteReferenceNames> ResolveForListAsync(
        IEnumerable<Note> notes, bool includeDocuments, CancellationToken ct) =>
        Build(notes, knownFollowUp: null, includeDocuments, ct);

    public Task<NoteReferenceNames> ResolveAsync(Note note, TaskItem? followUpTask, CancellationToken ct) =>
        Build([note], followUpTask, includeDocuments: true, ct);

    private async Task<NoteReferenceNames> Build(
        IEnumerable<Note> notes, TaskItem? knownFollowUp, bool includeDocuments, CancellationToken ct)
    {
        var list = notes.ToList();
        if (list.Count == 0)
        {
            return NoteReferenceNames.Empty;
        }

        // The owner references are optional and mutually exclusive: skipping the empty ones is not a
        // micro-optimisation, it is four queries a typical page never issues.
        var partnerIds = Ids(list, n => n.PartnerId);
        var campaignIds = Ids(list, n => n.CampaignId);
        var projectIds = Ids(list, n => n.ProjectId);
        var contactIds = Ids(list, n => n.ContactId);
        var taskIds = Ids(list, n => n.TaskId);

        // The follow-ups, keyed on the notes that caused them. Skipped exactly as the four unused owner kinds
        // are — a page of notes none of which required a follow-up issues no query at all, which is most pages.
        // The flag is what gates it rather than a speculative lookup: a note that recorded no follow-up cannot
        // have one, so there is nothing a query could find.
        //
        // A caller that has just written the task hands it over instead, and then no query runs at all. That is
        // not an optimisation: the write path's task is staged in the change tracker until TransactionBehavior
        // commits, so a query issued here returns nothing and the response would report a follow-up that had
        // just been created as missing.
        var followUpNoteIds = list.Where(n => n.FollowUpRequired).Select(n => n.Id).Distinct().ToList();
        IReadOnlyList<TaskItem> followUpTasks = knownFollowUp is { } written
            ? [written]
            : followUpNoteIds.Count == 0
                ? []
                : await tasks.ListBySourceNoteIdsAsync(followUpNoteIds, ct);

        var ptrs = partnerIds.Count == 0 ? [] : await partners.ListByIdsAsync(partnerIds, ct);
        var cmps = campaignIds.Count == 0 ? [] : await campaigns.ListByIdsAsync(campaignIds, ct);
        var prjs = projectIds.Count == 0 ? [] : await projects.ListByIdsAsync(projectIds, ct);
        var ctcs = contactIds.Count == 0 ? [] : await contacts.ListByIdsAsync(contactIds, ct);
        var tsks = taskIds.Count == 0 ? [] : await tasks.ListByIdsAsync(taskIds, ct);

        // One lookup for every tag on the page, retired included — a note still reads back the name of a tag it was
        // written with. Skipped when no row carries one. Tag ids come from their own table, so they fold into the
        // same map as the owners without colliding.
        var tagIds = list.SelectMany(n => n.TagIds).Distinct().ToList();
        var tgs = tagIds.Count == 0 ? [] : await tagRepository.ListByIdsAsync(tagIds, ct);

        // The author is required on every note, so this lookup always has work. The seam does not filter by
        // active state — a note written by somebody who has since left still reads with their name, which is
        // the point of keeping the record.
        var userIds = list.Select(n => n.AuthorUserId).Distinct().ToList();
        var userNames = await users.GetDisplayNamesAsync(userIds, ct);

        var attachments = includeDocuments ? await AttachmentsAsync(list, ct) : [];

        return NoteReferenceNames.From(
            // SourceNoteId is non-null on every row this query returns — it is what the query matched on — so
            // the projection reads it directly rather than defending against a null it cannot see.
            followUpTasks.Select(t => (
                t.SourceNoteId!.Value,
                // { Id, DisplayName }, the shape TaskMappers.Ref builds for the same value — so a status reads
                // identically whether it arrives on a task or on the note that caused it.
                new NoteFollowUpDto(t.Id, t.Title, new CatalogueRefDto(t.Status.Id, t.Status.DisplayName)))),
            attachments,
            userNames.Select(pair => (pair.Key, pair.Value)),
            ptrs.Select(p => (p.Id, p.Name)),
            cmps.Select(c => (c.Id, c.Name)),
            // A project and a task both label themselves with `Title` rather than `Name`. The other three use
            // `Name`, so the accessor is not uniform here and the two exceptions are worth reading together
            // rather than discovering one at a time.
            prjs.Select(p => (p.Id, p.Title)),
            ctcs.Select(c => (c.Id, c.Name)),
            tsks.Select(t => (t.Id, t.Title)),
            tgs.Select(t => (t.Id, t.Name)));
    }

    /// <summary>
    /// One documents lookup and one document-types lookup for the whole page, skipped when no note carries a
    /// link. A removed document is absent from the lookup and so drops out of its note; the note still reads.
    /// Each note's list follows its own link positions.
    /// </summary>
    private async Task<List<(Guid NoteId, IReadOnlyCollection<NoteAttachmentDto> Attachments)>> AttachmentsAsync(
        List<Note> notes, CancellationToken ct)
    {
        var ids = notes.SelectMany(n => n.DocumentIds).Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var found = (await documents.ListByIdsAsync(ids, ct)).ToDictionary(d => d.Id);
        var typeIds = found.Values.Select(d => d.DocumentTypeId).Distinct().ToList();
        var types = typeIds.Count == 0
            ? new Dictionary<Guid, string>()
            : (await documentTypes.ListByIdsAsync(typeIds, ct)).ToDictionary(t => t.Id, t => t.Name);

        return notes
            .Where(n => n.DocumentIds.Count > 0)
            .Select(n => (n.Id, (IReadOnlyCollection<NoteAttachmentDto>)n.DocumentIds
                .Where(found.ContainsKey)
                .Select(id => found[id])
                .Select(d => new NoteAttachmentDto(
                    d.Id, d.Title, d.OriginalFileName, d.ContentType, d.SizeBytes,
                    new CatalogueRefDto(
                        d.DocumentTypeId.ToString(),
                        types.TryGetValue(d.DocumentTypeId, out var name) ? name : d.DocumentTypeId.ToString())))
                .ToList()))
            .ToList();
    }

    private static List<Guid> Ids(IEnumerable<Note> notes, Func<Note, Guid?> select) =>
        notes.Select(select).Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();
}
