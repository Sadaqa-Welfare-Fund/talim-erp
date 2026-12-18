using System.Text.Json;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.Srm.Application.Features.Search.Queries.SearchRecords;

namespace Talim.Erp.Srm.Api.Endpoints.Search;

/// <summary>
/// Maps the wire filter tree onto the query's raw input, shape for shape. No validation here: every rule (and its
/// 400 path) is the parser's. A JSON value becomes text — a string as itself, a JSON <c>null</c> as null, anything
/// else (booleans, numbers, objects) as its raw JSON, which the parser accepts (<c>true</c>) or refuses.
/// </summary>
internal static class SearchFilterRequestMapper
{
    public static SearchFilterInput? ToInput(SearchFilterRequest? filter) =>
        filter is null
            ? null
            : new SearchFilterInput(filter.Match, filter.Conditions?.Select(ToInput).ToList());

    private static SearchConditionInput? ToInput(SearchConditionRequest? condition) =>
        condition is null
            ? null
            : new SearchConditionInput(
                condition.Field,
                condition.Operator,
                condition.Values?.Select(ToText).ToList(),
                ToInput(condition.Group));

    private static string? ToText(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        _ => value.GetRawText(),
    };
}
