using System.Linq.Expressions;
using Ardalis.Specification;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.Srm.Domain.Common.Tags;
using Talim.Erp.Srm.Domain.Notes.Aggregates;

namespace Talim.Erp.Srm.Domain.Notes.Specifications;

/// <summary>Paged + ordered spec for the notes list: the body search, the author and owner filters, the
/// written-date window, plus ordering and the page window. Also serves the total count — Ardalis
/// <c>CountAsync</c> evaluates criteria-only, so counting with this spec ignores the paging and reflects the
/// filter. That shared evaluation is why the filters live here rather than in the repository: a filter the
/// count cannot see would make <c>totalCount</c> describe a different query than the page.
/// <para>
/// Nothing here mentions <c>IsDeleted</c>, and nothing here calls <c>IgnoreQueryFilters</c>. The global
/// soft-delete filter is the entire hiding mechanism for a retracted note; a spec that opted out of it would be
/// the one way a retracted note could leak back into a read.
/// </para></summary>
public sealed class NotesListSpecification : Specification<Note>
{
    public NotesListSpecification(
        string? search,
        IEnumerable<Guid>? authorUserIds,
        IEnumerable<Guid>? partnerIds,
        IEnumerable<Guid>? campaignIds,
        IEnumerable<Guid>? projectIds,
        IEnumerable<Guid>? contactIds,
        IEnumerable<Guid>? taskIds,
        DateOnly? createdFrom,
        DateOnly? createdTo,
        int pageNumber,
        int pageSize,
        IEnumerable<Guid>? tagIds = null)
    {
        if (!string.IsNullOrWhiteSpace(search))
        {
            // Lower-case both sides for a case-insensitive match (LOWER(body) LIKE '%term%'). We stay on BCL
            // string methods rather than EF.Functions.ILike so the Domain spec keeps no EF/Npgsql dependency
            // (enforced by the Domain_layer_has_no_infrastructure_dependencies arch test).
            var term = search.Trim().ToLower();
            Query.Where(n => n.Body.ToLower().Contains(term));
        }

        // ── Reference filters ─────────────────────────────────────────────────
        // Every one of these is a scalar column — a note has one author and exactly one owner — so the ids
        // WITHIN a filter OR, and must. ANDing two values of a single-valued column is unsatisfiable and would
        // return an empty page for every multi-value request, reading as a bug. Membership is the only
        // meaningful semantic. Tags are the exception further down: they are a link table, and AND.
        //
        // The author filter still ANDs with everything: a note really can be written by one person about one
        // partner, so narrowing by both is a question with an answer.
        Membership(authorUserIds, ids => n => ids.Contains(n.AuthorUserId));

        // The owner filters do NOT get one Where each. The same argument runs one level up: the five owner
        // columns are one owner expressed five ways, held to exactly one non-null by
        // Note.RequireExactlyOneOwner. Separate Where clauses would AND them, asking for a note with two owners
        // — unsatisfiable for every row, so `partnerIds=A&taskIds=B` came back empty whatever the data.
        //
        // Widening across the kinds the caller NAMED is not reaching through the ownership chain: a note owned
        // by a task belonging to a named partner is still not returned, because its owner is the task and the
        // task filter is what would have to name it. `note-api` states that boundary.
        var ownerMatch = OwnerFilter.AnyNamedKind<Note>(
            (partnerIds, ids => n => n.PartnerId != null && ids.Contains(n.PartnerId.Value)),
            (campaignIds, ids => n => n.CampaignId != null && ids.Contains(n.CampaignId.Value)),
            (projectIds, ids => n => n.ProjectId != null && ids.Contains(n.ProjectId.Value)),
            (contactIds, ids => n => n.ContactId != null && ids.Contains(n.ContactId.Value)),
            (taskIds, ids => n => n.TaskId != null && ids.Contains(n.TaskId.Value)));

        if (ownerMatch is not null)
        {
            // One Where, so the disjunction stays intact and the group as a whole ANDs with the filters around
            // it — and stays inside the specification, which keeps CountAsync and the page on one query.
            Query.Where(ownerMatch);
        }

        // Tags AND, unlike everything above: a note carries many, so each named tag narrows — one EXISTS per
        // distinct tag, through the shared tag core. Retracted notes stay out because the global soft-delete
        // filter applies to the note, whose links are reached only through it.
        foreach (var carriesTag in TagLinks.CarryingAll<Note, NoteTag>(n => n.Tags, tagIds))
        {
            Query.Where(carriesTag);
        }

        // The window is over when the note was written, which for an append-only record is the only date it
        // has. Both bounds are named in days and inclusive of the days they name — which the upper bound
        // achieves by testing the *next* day's midnight with `<`, since the column stores an instant and a
        // note written at 16:40 is not `<=` the midnight that opened its day. `list-date-windows` states it.
        //
        // The expanded instants are hoisted into locals so the expression trees capture values rather than a
        // call EF would have to translate.
        var createdFromUtc = DayWindow.StartOfDayUtc(createdFrom);
        if (createdFromUtc is not null)
        {
            Query.Where(n => n.CreatedOnUtc >= createdFromUtc);
        }

        var createdToUtc = DayWindow.EndOfDayExclusiveUtc(createdTo);
        if (createdToUtc is not null)
        {
            Query.Where(n => n.CreatedOnUtc < createdToUtc);
        }

        Query
            // The list returns each note whole, tags included — there is no single-note read to carry them.
            // One collection, so one joined query is fine; Ardalis' Include keeps the Domain free of EF.
            .Include(n => n.Tags)
            // Attachments too. Two collections in one joined query would multiply rows, so the read splits.
            .Include(n => n.Documents)
            .AsSplitQuery()
            // Newest first: a note is read as a feed, and the most recent observation is the one that matters.
            // The id is a tiebreak rather than decoration — two notes written in the same tick would otherwise
            // have no defined relative order, and a row could appear on two pages or on none.
            .OrderByDescending(n => n.CreatedOnUtc)
            .ThenByDescending(n => n.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            // Read-only projection — the list result is mapped to a DTO and never mutated, so we skip change
            // tracking. AsNoTracking here is the Ardalis.Specification builder extension (not EF directly), so
            // the Domain spec keeps no infrastructure dependency.
            .AsNoTracking();
    }

    private void Membership(IEnumerable<Guid>? ids, Func<List<Guid>, Expression<Func<Note, bool>>> build)
    {
        var set = NonEmpty(ids);
        if (set.Count > 0)
        {
            Query.Where(build(set));
        }
    }

    /// <summary>An empty id is not a reference: drop it rather than reject it. This is a filter, not a write.</summary>
    private static List<Guid> NonEmpty(IEnumerable<Guid>? ids) => OwnerFilter.NonEmpty(ids);
}
