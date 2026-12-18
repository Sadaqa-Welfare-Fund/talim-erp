using System.Text.Json;
using System.Text.Json.Serialization;

namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>
/// One filter condition: either <c>{ "field", "operator", "values" }</c> or <c>{ "group": { "match", "conditions" } }</c>
/// — both or neither is a 400. <c>values</c> holds strings (ids, status names, ISO <c>yyyy-MM-dd</c> days, <c>me</c>)
/// or JSON booleans for <c>is</c>; at most 50. Typed as <see cref="JsonElement"/> so a JSON <c>true</c> and the string
/// <c>"true"</c> are both accepted and anything malformed is a 400 on its own path rather than a body-level parse
/// error. An unknown member is refused (400).
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SearchConditionRequest(
    string? Field = null,
    string? Operator = null,
    IReadOnlyList<JsonElement>? Values = null,
    SearchFilterRequest? Group = null);
