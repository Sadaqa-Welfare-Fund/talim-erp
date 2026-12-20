using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Common.Tags;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Enums;

namespace Talim.Erp.Srm.Domain.Contacts.Specifications;

/// <summary>Paged + ordered spec for the contacts list: the search, scalar and catalogue filters, plus ordering
/// and the page window. Also serves the total count — Ardalis <c>CountAsync</c> evaluates criteria-only, so
/// counting with this spec ignores the paging and reflects the filter. That shared evaluation is why the
/// catalogue filters live here rather than in the repository: a filter the count cannot see would make
/// <c>totalCount</c> describe a different query than the page.</summary>
public sealed class ContactsListSpecification : Specification<Contact>
{
    public ContactsListSpecification(
        string? search,
        bool? isActive,
        ContactType? contactType,
        IEnumerable<Guid>? countryIds,
        IEnumerable<Guid>? languageIds,
        Guid? partnerId,
        int pageNumber,
        int pageSize,
        IEnumerable<Guid>? tagIds = null)
    {
        if (!string.IsNullOrWhiteSpace(search))
        {
            // Lower-case both sides for a case-insensitive match (LOWER(name) LIKE '%term%'). We stay on BCL
            // string methods rather than EF.Functions.ILike so the Domain spec keeps no EF/Npgsql dependency
            // (enforced by the Domain_layer_has_no_infrastructure_dependencies arch test).
            var term = search.Trim().ToLower();
            Query.Where(c => c.Name.ToLower().Contains(term));
        }

        // Scalar-column filters — bool/SmartEnum/Guid columns translate directly.
        if (isActive is not null)
        {
            Query.Where(c => c.IsActive == isActive);
        }

        if (contactType is not null)
        {
            Query.Where(c => c.ContactType == contactType);
        }

        if (partnerId is not null)
        {
            Query.Where(c => c.PartnerId == partnerId);
        }

        // ── Catalogue filters ─────────────────────────────────────────────────
        // The two catalogue filters combine their ids differently, and the difference is the cardinality of
        // the reference, not a preference.

        // Languages are many, so each id gets its own EXISTS over the link table and they AND: supplying two
        // language ids asks for a contact who speaks both, so every id added can only narrow. One `IN` would
        // be OR — a different question. Reaching the rows at all is what the read-only link navigation is
        // for; the id accessor projects in memory and cannot be part of a predicate.
        foreach (var languageId in NonEmpty(languageIds))
        {
            var id = languageId;
            Query.Where(c => c.Languages.Any(l => l.LanguageId == id));
        }

        // Tags AND like the languages — one EXISTS per distinct tag, through the shared tag core.
        foreach (var carriesTag in TagLinks.CarryingAll<Contact, ContactTag>(c => c.Tags, tagIds))
        {
            Query.Where(carriesTag);
        }

        // Countries are one, so this filter ORs — and must. CountryId is a scalar column, not a link table: a
        // contact is in exactly one country, so ANDing two country ids is unsatisfiable and would return an
        // empty page for every multi-value request, reading as a bug. Membership is the only meaningful
        // semantic here. Note this is the opposite of the partner country filter, where a partner operates in
        // many countries and the ids narrow; it is the same reasoning that makes `partnerTypeIds` OR over
        // there, that field being scalar for the same reason.
        var countries = NonEmpty(countryIds);
        if (countries.Count > 0)
        {
            // A contact with no country is in no country, so it drops out of a country-filtered page and out of
            // that page's totalCount. That is the answer the filter should give; it is written down because it
            // is a behaviour this filter did not have before the field became optional.
            Query.Where(c => c.CountryId != null && countries.Contains(c.CountryId.Value));
        }

        Query
            // Name, then id. The index on Name is non-unique (ContactConfiguration.cs:103) — a directory of
            // people has repeated names by nature — so name alone is not a total order, and rows sharing one
            // can be returned on two pages or on none as offset paging walks them. `paged-query-ordering`.
            .OrderBy(c => c.Name)
            .ThenBy(c => c.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            // Read-only projection — the list result is mapped to a DTO and never mutated, so we skip change
            // tracking. AsNoTracking here is the Ardalis.Specification builder extension (not EF directly), so
            // the Domain spec keeps no infrastructure dependency.
            .AsNoTracking();
    }

    /// <summary>An empty id is not a reference: drop it rather than reject it. This is a filter, not a write —
    /// and the write path already drops empty ids from a bare id list.</summary>
    private static List<Guid> NonEmpty(IEnumerable<Guid>? ids) =>
        ids is null ? [] : ids.Where(id => id != Guid.Empty).Distinct().ToList();
}
