namespace Talim.Erp.Srm.Application.Features.Search.Queries.SearchRecords;

/// <summary>
/// The raw filter tree as the caller sent it (spec §4.1), before validation: <c>match</c> is <c>all</c> | <c>any</c>
/// and every condition is either a field condition or a group. Values arrive as text (a JSON boolean as
/// <c>true</c>/<c>false</c>). <see cref="SearchFilterParser"/> turns it into the validated
/// <c>SearchFilter</c> or the 400s.
/// </summary>
public sealed record SearchFilterInput(string? Match, IReadOnlyList<SearchConditionInput?>? Conditions);

/// <summary>A raw condition: <see cref="Field"/>/<see cref="Operator"/>/<see cref="Values"/>, or
/// <see cref="Group"/> — never both, never neither.</summary>
public sealed record SearchConditionInput(
    string? Field,
    string? Operator,
    IReadOnlyList<string?>? Values,
    SearchFilterInput? Group);
