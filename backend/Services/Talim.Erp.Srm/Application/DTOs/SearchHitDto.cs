namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// One global-search hit: what the record is, how it reads in a result row, and where it sits.
/// <para>
/// <see cref="Excerpt"/> is set for Notes and Documents only. <see cref="StatusDisplayName"/> is null when the type
/// has no status or the stored value is not a known member. <see cref="Parent"/> is the most specific ancestor the
/// caller may read, or null when there is none. <see cref="Responsible"/> is null only when the record names
/// nobody.
/// </para>
/// </summary>
public sealed record SearchHitDto(
    string EntityType,
    Guid EntityId,
    string Title,
    string? Code,
    string? Excerpt,
    string? Status,
    string? StatusDisplayName,
    SearchParentDto? Parent,
    UserRefDto? Responsible,
    DateTimeOffset UpdatedOnUtc);

/// <summary>A hit's readable ancestor. <see cref="Name"/> is null when it could not be resolved; the link stays.
/// </summary>
public sealed record SearchParentDto(string EntityType, Guid EntityId, string? Name);

/// <summary>A type facet bucket: how many hits a readable type has for the same predicate.</summary>
public sealed record SearchTypeFacetDto(string Key, int Count);

/// <summary>One quick-search group: a type, its total hit count and its top hits.</summary>
public sealed record QuickSearchGroupDto(string EntityType, int Count, IReadOnlyList<SearchHitDto> Items);

/// <summary>A status facet bucket: the stored status name, its display name and its hit count.</summary>
public sealed record SearchStatusFacetDto(string Key, string DisplayName, int Count);

/// <summary>A labelled facet bucket (a tag, a country, a responsible user). <see cref="Name"/> falls back to the id
/// when the label cannot be resolved.</summary>
public sealed record SearchRefFacetDto(Guid Id, string Name, int Count);

/// <summary>
/// The field facets of a search page (spec §4.4), over exactly the listed rows. <see cref="Status"/> is null unless
/// exactly one type is selected and that type has statuses.
/// </summary>
public sealed record SearchFieldFacetsDto(
    IReadOnlyList<SearchStatusFacetDto>? Status,
    IReadOnlyList<SearchRefFacetDto> Tags,
    IReadOnlyList<SearchRefFacetDto> Countries,
    IReadOnlyList<SearchRefFacetDto> Responsible)
{
    /// <summary>No buckets, no status facet.</summary>
    public static SearchFieldFacetsDto Empty { get; } = new(null, [], [], []);
}
