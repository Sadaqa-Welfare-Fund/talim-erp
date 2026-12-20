using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Search.Queries.QuickSearch;

/// <summary>The palette's answer: non-empty groups ordered by their best hit's rank, and the sum of their counts.
/// </summary>
public sealed record QuickSearchResult(IReadOnlyList<QuickSearchGroupDto> Groups, int Total);
