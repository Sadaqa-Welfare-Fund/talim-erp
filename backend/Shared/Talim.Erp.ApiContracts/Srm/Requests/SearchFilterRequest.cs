using System.Text.Json.Serialization;

namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>
/// The <c>filter</c> member of <c>POST /api/srm/search</c>: <c>match</c> is <c>all</c> (AND) | <c>any</c> (OR) and
/// <c>conditions</c> is non-empty. One level of groups at most; at most 20 field conditions in all (group children
/// included). An unknown member is refused (400).
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SearchFilterRequest(
    string? Match = null,
    IReadOnlyList<SearchConditionRequest?>? Conditions = null);
