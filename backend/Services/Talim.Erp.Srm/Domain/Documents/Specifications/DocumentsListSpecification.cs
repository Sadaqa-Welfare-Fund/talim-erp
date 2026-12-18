using System.Linq.Expressions;
using Ardalis.Specification;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.Srm.Domain.Common.Tags;
using Talim.Erp.Srm.Domain.Documents.Aggregates;

namespace Talim.Erp.Srm.Domain.Documents.Specifications;

/// <summary>Paged + ordered spec for the documents list: the free-text search, the type, owner and uploader
/// filters, the upload-date window, plus ordering and the page window. Also serves the total count — Ardalis
/// <c>CountAsync</c> evaluates criteria-only, so counting with this spec ignores the paging and reflects the
/// filter. That shared evaluation is why the filters live here rather than in the repository: a filter the count
/// cannot see would make <c>totalCount</c> describe a different query than the page.
/// <para>
/// Nothing here mentions <c>IsDeleted</c>, and nothing here calls <c>IgnoreQueryFilters</c>. The global
/// soft-delete filter is the entire hiding mechanism for a removed document; a spec that opted out of it would
/// be the one way a removed document could leak back into a read.
/// </para></summary>
public sealed class DocumentsListSpecification : Specification<Document>
{
    public DocumentsListSpecification(
        string? search,
        IEnumerable<Guid>? documentTypeIds,
        IEnumerable<Guid>? uploadedByUserIds,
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
            // Title and description both, because a document is found by either — the name someone gave it or
            // the note explaining what it is. Lower-case both sides for a case-insensitive match; we stay on BCL
            // string methods rather than EF.Functions.ILike so the Domain spec keeps no EF/Npgsql dependency
            // (enforced by the Domain_layer_has_no_infrastructure_dependencies arch test).
            var term = search.Trim().ToLower();
            Query.Where(d =>
                d.Title.ToLower().Contains(term)
                || (d.Description != null && d.Description.ToLower().Contains(term)));
        }

        // ── Reference filters ─────────────────────────────────────────────────
        // Every one of these is a scalar column — a document has one type, one uploader and exactly one owner —
        // so the ids WITHIN a filter OR, and must. ANDing two values of a single-valued column is unsatisfiable
        // and would return an empty page for every multi-value request, reading as a bug. Membership is the only
        // meaningful semantic. Tags are the exception further down: they are a link table, and AND.
        //
        // Type and uploader still AND with each other and with everything below: a document really can be of one
        // type and uploaded by one person, so narrowing by both is a question with an answer.
        Membership(documentTypeIds, ids => d => ids.Contains(d.DocumentTypeId));
        Membership(uploadedByUserIds, ids => d => ids.Contains(d.UploadedByUserId));

        // The owner filters do NOT get one Where each, and that is the whole point of the fold. The same
        // argument as above runs one level up: the five owner columns are one owner expressed five ways, held to
        // exactly one non-null by Document.RequireExactlyOneOwner. Separate Where clauses would AND them, asking
        // for a document with two owners — unsatisfiable for every row in the table, so `partnerIds=A&
        // projectIds=B` came back empty whatever the data. OwnerFilter folds only the kinds the caller named
        // into a single OR predicate, so naming two returns the union and naming one is unchanged.
        var ownerMatch = OwnerFilter.AnyNamedKind<Document>(
            (partnerIds, ids => d => d.PartnerId != null && ids.Contains(d.PartnerId.Value)),
            (campaignIds, ids => d => d.CampaignId != null && ids.Contains(d.CampaignId.Value)),
            (projectIds, ids => d => d.ProjectId != null && ids.Contains(d.ProjectId.Value)),
            (contactIds, ids => d => d.ContactId != null && ids.Contains(d.ContactId.Value)),
            (taskIds, ids => d => d.TaskId != null && ids.Contains(d.TaskId.Value)));

        if (ownerMatch is not null)
        {
            // One Where, so the disjunction stays intact and the group as a whole ANDs with the filters around
            // it. It also stays inside the specification, which is what keeps CountAsync and the page describing
            // one query.
            Query.Where(ownerMatch);
        }

        // Tags AND, unlike everything above: a document carries many, so each named tag narrows — one EXISTS per
        // distinct tag, through the shared tag core. Removed documents stay out because the global soft-delete
        // filter applies to the document, whose links are reached only through it.
        foreach (var carriesTag in TagLinks.CarryingAll<Document, DocumentTag>(d => d.Tags, tagIds))
        {
            Query.Where(carriesTag);
        }

        // The window is over when the document was uploaded, which for a record whose bytes never change is the
        // only date it has. Both bounds are named in days and inclusive of the days they name — which the upper
        // bound achieves by testing the *next* day's midnight with `<`, since the column stores an instant and a
        // document uploaded at 16:40 is not `<=` the midnight that opened its day. `list-date-windows` states it.
        //
        // The expanded instants are hoisted into locals so the expression trees capture values rather than a
        // call EF would have to translate.
        var createdFromUtc = DayWindow.StartOfDayUtc(createdFrom);
        if (createdFromUtc is not null)
        {
            Query.Where(d => d.CreatedOnUtc >= createdFromUtc);
        }

        var createdToUtc = DayWindow.EndOfDayExclusiveUtc(createdTo);
        if (createdToUtc is not null)
        {
            Query.Where(d => d.CreatedOnUtc < createdToUtc);
        }

        Query
            // The list returns each document whole, tags included — there is no single-document read to carry
            // them. One collection, so one joined query is fine.
            .Include(d => d.Tags)
            // Newest first: the document just filed is the one someone is looking for. The id is a tiebreak
            // rather than decoration — two documents uploaded in the same tick would otherwise have no defined
            // relative order, and a row could appear on two pages or on none.
            .OrderByDescending(d => d.CreatedOnUtc)
            .ThenByDescending(d => d.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            // Read-only projection — the list result is mapped to a DTO and never mutated, so we skip change
            // tracking. AsNoTracking here is the Ardalis.Specification builder extension (not EF directly), so
            // the Domain spec keeps no infrastructure dependency.
            .AsNoTracking();
    }

    private void Membership(IEnumerable<Guid>? ids, Func<List<Guid>, Expression<Func<Document, bool>>> build)
    {
        var set = NonEmpty(ids);
        if (set.Count > 0)
        {
            Query.Where(build(set));
        }
    }

    /// <summary>An empty id is not a reference: drop it rather than reject it. This is a filter, not a write.
    /// Delegates so the AND filters here and the owner group inside <see cref="OwnerFilter"/> share one
    /// definition of "supplied" rather than keeping a copy each.</summary>
    private static List<Guid> NonEmpty(IEnumerable<Guid>? ids) => OwnerFilter.NonEmpty(ids);
}
