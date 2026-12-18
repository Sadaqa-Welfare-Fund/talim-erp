namespace Talim.Erp.Srm.Application.Common.Search;

/// <summary>One page of search rows plus the type facet: hit counts per readable type for the same predicate
/// without the selected-type restriction. Types with no hit are absent.</summary>
public sealed record SearchPage(IReadOnlyList<SearchRow> Rows, IReadOnlyDictionary<SrmModule, int> TypeCounts);

/// <summary>A facet bucket keyed by a stored string (a status name) and its hit count.</summary>
public sealed record SearchKeyCount(string Key, int Count);

/// <summary>A facet bucket keyed by an id (a tag, a country, a responsible user) and its hit count.</summary>
public sealed record SearchIdCount(Guid Id, int Count);

/// <summary>
/// The field facets of a search page (spec §4.4), each the top buckets by count (ties by key ascending) over exactly
/// the rows the page lists: readable ∩ selected types, the text match and the filter tree. No per-facet exclusion.
/// <para><see cref="Statuses"/> is null unless exactly one type is selected and that type has statuses (statuses
/// differ per type). Ids are bare; labels are the caller's business.</para>
/// </summary>
public sealed record SearchFacetCounts(
    IReadOnlyList<SearchKeyCount>? Statuses,
    IReadOnlyList<SearchIdCount> Tags,
    IReadOnlyList<SearchIdCount> Countries,
    IReadOnlyList<SearchIdCount> Responsible)
{
    /// <summary>No buckets, no status facet.</summary>
    public static SearchFacetCounts Empty { get; } = new(null, [], [], []);
}

/// <summary>One quick-search group: a type's total hit count and its top rows.</summary>
public sealed record SearchQuickGroup(SrmModule Type, int Count, IReadOnlyList<SearchRow> Rows);

/// <summary>
/// The read side of global search over the <c>SearchDocuments</c> projection (bespoke; Application never sees the
/// Infrastructure row type). Matching and ranking follow spec §3.4; ancestry follows §3.3.
/// </summary>
public interface ISearchReadRepository
{
    /// <summary>Normalises <paramref name="text"/> with the same database function that feeds the index columns
    /// (lower + unaccent), trimmed. Null when nothing is left.</summary>
    Task<string?> NormalizeAsync(string text, CancellationToken ct);

    /// <summary>One page of matching rows (1-based <paramref name="pageNumber"/>) and the type facet.</summary>
    Task<SearchPage> SearchAsync(SearchCriteria criteria, int pageNumber, int pageSize, CancellationToken ct);

    /// <summary>The field facets (status, tags, countries, responsible) over the page's rows, the top
    /// <paramref name="top"/> buckets each; at most one query per facet. Nothing is queried when no type is readable
    /// or the selection is empty.</summary>
    Task<SearchFacetCounts> FacetsAsync(SearchCriteria criteria, int top, CancellationToken ct);

    /// <summary>Per readable-and-selected type, the top <paramref name="perType"/> rows by relevance and the type's
    /// hit count. Empty groups are omitted; groups are ordered by their best hit's rank.</summary>
    Task<IReadOnlyList<SearchQuickGroup>> QuickAsync(SearchCriteria criteria, int perType, CancellationToken ct);

    /// <summary>The owner links for the page's parent chains, in at most one query per source table
    /// (Tasks, Projects, Contacts).</summary>
    Task<SearchAncestors> GetAncestorsAsync(IReadOnlyCollection<SearchRow> rows, CancellationToken ct);
}
