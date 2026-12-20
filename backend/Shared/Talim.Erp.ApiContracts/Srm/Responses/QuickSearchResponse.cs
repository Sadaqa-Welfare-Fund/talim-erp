namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>The palette's answer: non-empty groups ordered by their best hit's rank, and the sum of their counts.
/// </summary>
public sealed record QuickSearchResponse(IReadOnlyList<QuickSearchGroupResponse> Groups, int Total);

/// <summary>One type's top hits and its total hit count.</summary>
public sealed record QuickSearchGroupResponse(string EntityType, int Count, IReadOnlyList<SearchHitResponse> Items);
