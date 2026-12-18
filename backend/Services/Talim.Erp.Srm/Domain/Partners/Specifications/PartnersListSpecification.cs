using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Common.Tags;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;

namespace Talim.Erp.Srm.Domain.Partners.Specifications;

/// <summary>Paged + ordered spec for the partners list: the search, scalar and catalogue filters, plus ordering
/// and the page window. Also serves the total count — Ardalis <c>CountAsync</c> evaluates criteria-only,
/// so counting with this spec ignores the paging and reflects the filter. That shared evaluation is why the
/// catalogue filters live here rather than in the repository: a filter the count cannot see would make
/// <c>totalCount</c> describe a different query than the page.</summary>
public sealed class PartnersListSpecification : Specification<Partner>
{
    public PartnersListSpecification(
        string? search,
        PartnerStatus? status,
        RiskLevel? riskLevel,
        bool? mouSigned,
        bool? approvedForNewProjects,
        IEnumerable<Guid>? countryIds,
        IEnumerable<Guid>? languageMatchedPartnerIds,
        IEnumerable<Guid>? servedProgramAreaIds,
        IEnumerable<Guid>? judgedProgramAreaIds,
        IEnumerable<Guid>? redFlagIds,
        IEnumerable<Guid>? partnerTypeIds,
        int pageNumber,
        int pageSize,
        string? sortBy = null,
        string? sortDirection = null,
        IEnumerable<Guid>? tagIds = null)
    {
        if (!string.IsNullOrWhiteSpace(search))
        {
            // Lower-case both sides for a case-insensitive match (LOWER(name) LIKE '%term%'). We stay on BCL
            // string methods rather than EF.Functions.ILike so the Domain spec keeps no EF/Npgsql dependency
            // (enforced by the Domain_layer_has_no_infrastructure_dependencies arch test).
            var term = search.Trim().ToLower();
            Query.Where(p => p.Name.ToLower().Contains(term));
        }

        if (status is not null)
        {
            Query.Where(p => p.Status == status);
        }

        // Scalar-column filters — SmartEnum/bool columns translate directly.
        if (riskLevel is not null)
        {
            Query.Where(p => p.RiskLevel == riskLevel);
        }

        if (mouSigned is not null)
        {
            Query.Where(p => p.MouSigned == mouSigned);
        }

        if (approvedForNewProjects is not null)
        {
            Query.Where(p => p.ApprovedForNewProjects == approvedForNewProjects);
        }

        // ── Catalogue filters ─────────────────────────────────────────────────
        // Each id gets its own EXISTS over the link table, and they AND: supplying two country ids asks for a
        // partner operating in both, so every id added can only narrow. One `IN` would be OR — a different
        // question. Reaching the rows at all is what the read-only link navigations are for; the id accessors
        // project in memory and cannot be part of a predicate.

        foreach (var countryId in NonEmpty(countryIds))
        {
            var id = countryId;
            Query.Where(p => p.Countries.Any(c => c.CountryId == id));
        }

        // Languages are not held by the partner — they are the union of what its linked, ACTIVE contacts
        // speak — so this filter arrives already resolved to the partner ids that qualify. The predicate stays
        // HERE rather than in the repository because CountAsync evaluates this specification: a filter the
        // count cannot see would make totalCount describe a different query than the page
        // (NotesListSpecification states the same rule).
        //
        // null means the caller supplied no language filter. An EMPTY list means it supplied one and nothing
        // matched, which must return an empty page — collapsing the two would turn a no-match into "no filter"
        // and hand back every partner.
        if (languageMatchedPartnerIds is not null)
        {
            var matched = languageMatchedPartnerIds as IReadOnlyCollection<Guid> ?? languageMatchedPartnerIds.ToList();
            Query.Where(p => matched.Contains(p.Id));
        }

        // Program areas carry two statements and are filtered as two. `Serves` is the partner's own claim;
        // anything else is our judgement of it. A role-blind filter would return "says it delivers Health" and
        // "we said avoid them for Health" as one answer — opposite statements the write side keeps apart.

        foreach (var programAreaId in NonEmpty(servedProgramAreaIds))
        {
            var id = programAreaId;
            Query.Where(p => p.ProgramAreas.Any(pa => pa.ProgramAreaId == id && pa.Role == ProgramAreaRole.Serves));
        }

        foreach (var programAreaId in NonEmpty(judgedProgramAreaIds))
        {
            var id = programAreaId;
            Query.Where(p => p.ProgramAreas.Any(pa => pa.ProgramAreaId == id && pa.Role != ProgramAreaRole.Serves));
        }

        foreach (var redFlagId in NonEmpty(redFlagIds))
        {
            var id = redFlagId;
            Query.Where(p => p.RedFlags.Any(f => f.RedFlagId == id));
        }

        // Tags AND like the catalogue filters above, through the shared tag conjunction (TagLinks) so every
        // tagged list filters the same way.
        foreach (var carriesTag in TagLinks.CarryingAll<Partner, PartnerTag>(p => p.Tags, tagIds))
        {
            Query.Where(carriesTag);
        }

        // The one filter that ORs, and deliberately: PartnerTypeId is a scalar column, not a link table — a
        // partner has exactly one type. ANDing two type ids is unsatisfiable, so it would return an empty page
        // for every multi-value request and read as a bug. Membership is the only meaningful semantic here.
        var partnerTypes = NonEmpty(partnerTypeIds);
        if (partnerTypes.Count > 0)
        {
            Query.Where(p => partnerTypes.Contains(p.PartnerTypeId));
        }

        // Allow-list. A client-supplied field name never reaches a property lookup: an unknown value falls
        // through to the default rather than erroring, so a renamed column degrades to "name A–Z" instead of a
        // 500. Every arm ends on Id. For the score arm that is load-bearing — two partners can share a score,
        // so without the tie-break rows sharing one can be returned on two pages or on none as offset paging
        // walks them. For the name arm it is now belt-and-braces: the unique index on lower("Name") means two
        // partners cannot share a name, so the tie-break can no longer fire. It is kept because it costs
        // nothing, and because it is what would still hold if the collation ever stopped being deterministic.
        // `paged-query-ordering`.
        var descending = string.Equals(sortDirection, "desc", StringComparison.OrdinalIgnoreCase);

        switch (sortBy?.ToLowerInvariant())
        {
            case "assessmentscore":
                // The leading key is deliberately direction-independent: false (0) sorts before true (1), so
                // partners with a score come first either way and the unrated land at the end. Postgres would
                // otherwise put nulls last on ASC and FIRST on DESC, opening a "best first" list with every
                // partner nobody has rated.
                var rankedByPresence = Query.OrderBy(p => p.AssessmentScore == null);

                _ = descending
                    ? rankedByPresence.ThenByDescending(p => p.AssessmentScore).ThenBy(p => p.Id)
                    : rankedByPresence.ThenBy(p => p.AssessmentScore).ThenBy(p => p.Id);
                break;

            case "name":
                _ = descending
                    ? Query.OrderByDescending(p => p.Name).ThenBy(p => p.Id)
                    : Query.OrderBy(p => p.Name).ThenBy(p => p.Id);
                break;

            default:
                // Today's order, reproduced exactly. sortDirection is ignored here on purpose — the default arm
                // is what an existing caller passing nothing already gets.
                Query.OrderBy(p => p.Name).ThenBy(p => p.Id);
                break;
        }

        Query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            // Read-only projection — the list result is mapped to a DTO and never mutated, so we skip
            // change tracking. AsNoTracking here is the Ardalis.Specification builder extension (not EF
            // directly), so the Domain spec keeps no infrastructure dependency.
            .AsNoTracking();
    }

    /// <summary>An empty id is not a reference: drop it rather than reject it. This is a filter, not a write —
    /// and the write path already drops empty ids from a bare id list.</summary>
    private static List<Guid> NonEmpty(IEnumerable<Guid>? ids) =>
        ids is null ? [] : ids.Where(id => id != Guid.Empty).Distinct().ToList();
}
