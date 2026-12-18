namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// <c>GET /search/fields</c>: the filter field registry as data, identical for every caller. <c>fields</c> are in
/// registry order; <c>statuses</c> lists each type that has statuses, in domain order, with display names.
/// </summary>
public sealed record SearchFieldsResponse(
    IReadOnlyList<SearchFieldResponse> Fields,
    IReadOnlyList<SearchTypeStatusesResponse> Statuses);

/// <summary>One filter field: wire <c>name</c>, accepted <c>operators</c> (wire names), the types it applies to,
/// where its values come from, and whether it matches anything under the given record (<c>isAncestry</c>).</summary>
public sealed record SearchFieldResponse(
    string Name,
    IReadOnlyList<string> Operators,
    IReadOnlyList<string> ApplicableTypes,
    SearchValueSourceResponse ValueSource,
    bool IsAncestry);

/// <summary>
/// Where a field's values come from. <c>kind</c>: <c>status</c> (see <c>statuses</c>; also <c>Type:Status</c>),
/// <c>enum</c> (<c>values</c>), <c>catalogue</c> (ids from <c>catalogue</c>, or per type from <c>catalogues</c>;
/// the key is the segment under <c>/api/srm/catalogues/</c>), <c>user</c> (user ids; <c>allowsMe</c>: also
/// <c>me</c>), <c>entity</c> (ids of <c>entityType</c> records), <c>boolean</c>, <c>date</c> (<c>yyyy-MM-dd</c>).
/// </summary>
public sealed record SearchValueSourceResponse(
    string Kind,
    string? Catalogue,
    IReadOnlyList<SearchTypeCatalogueResponse>? Catalogues,
    string? EntityType,
    IReadOnlyList<SearchEnumValueResponse>? Values,
    bool AllowsMe);

/// <summary>The catalogue a per-type field reads its ids from for one type.</summary>
public sealed record SearchTypeCatalogueResponse(string EntityType, string Catalogue);

/// <summary>A closed-set value: the <c>key</c> the filter takes and its <c>displayName</c>.</summary>
public sealed record SearchEnumValueResponse(string Key, string DisplayName);

/// <summary>A type's statuses with display names.</summary>
public sealed record SearchTypeStatusesResponse(string EntityType, IReadOnlyList<SearchEnumValueResponse> Statuses);
