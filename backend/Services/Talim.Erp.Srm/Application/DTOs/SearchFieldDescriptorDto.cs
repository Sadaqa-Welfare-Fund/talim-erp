namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// One filter field as data (spec §4.4, <c>GET /search/fields</c>): its wire name, the operators it accepts (wire
/// names), the types it applies to (in <c>SrmModule</c> order), where its values come from, and whether it is an ancestry field — one that
/// matches anything under the given record (<c>partner</c>, <c>campaign</c>, <c>project</c>).
/// </summary>
public sealed record SearchFieldDescriptorDto(
    string Name,
    IReadOnlyList<string> Operators,
    IReadOnlyList<string> ApplicableTypes,
    SearchValueSourceDto ValueSource,
    bool IsAncestry);

/// <summary>
/// Where a field's values come from. <see cref="Kind"/> is one of the
/// <see cref="Talim.Erp.ApiContracts.Srm.Constants.SearchValueSourceKinds"/> constants:
/// <list type="bullet">
/// <item><c>status</c> — the per-type statuses listed beside the fields (optionally qualified <c>Type:Status</c>);</item>
/// <item><c>enum</c> — the fixed <see cref="Values"/>;</item>
/// <item><c>catalogue</c> — ids from <see cref="Catalogue"/>, or from the per-type <see cref="Catalogues"/>;</item>
/// <item><c>user</c> — user ids (<see cref="AllowsMe"/>: also the literal <c>me</c>);</item>
/// <item><c>entity</c> — ids of <see cref="EntityType"/> records;</item>
/// <item><c>boolean</c>, <c>date</c> (<c>yyyy-MM-dd</c>).</item>
/// </list>
/// </summary>
public sealed record SearchValueSourceDto(
    string Kind,
    string? Catalogue = null,
    IReadOnlyList<SearchTypeCatalogueDto>? Catalogues = null,
    string? EntityType = null,
    IReadOnlyList<SearchEnumValueDto>? Values = null,
    bool AllowsMe = false);

/// <summary>The catalogue a per-type field (<c>recordType</c>) reads its ids from for one type.</summary>
public sealed record SearchTypeCatalogueDto(string EntityType, string Catalogue);

/// <summary>A closed-set value: the key the filter takes and its label.</summary>
public sealed record SearchEnumValueDto(string Key, string DisplayName);

/// <summary>A type's statuses, in domain order, with their labels.</summary>
public sealed record SearchTypeStatusesDto(string EntityType, IReadOnlyList<SearchEnumValueDto> Statuses);
