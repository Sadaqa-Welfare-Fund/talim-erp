using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Common.Search;

/// <inheritdoc cref="ISearchHitNamer"/>
public sealed class SearchHitNamer(
    ISearchReadRepository search,
    IInteractionEntityNameResolver entityNames,
    IUserDisplayNameDirectory userNames) : ISearchHitNamer
{
    private readonly ISearchReadRepository _search = search;
    private readonly IInteractionEntityNameResolver _entityNames = entityNames;
    private readonly IUserDisplayNameDirectory _userNames = userNames;

    public async Task<IReadOnlyList<SearchHitDto>> NameAsync(
        IReadOnlyList<SearchRow> rows,
        IReadOnlyList<SearchToken> tokens,
        IReadOnlyCollection<SrmModule> readable,
        CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var ancestors = await _search.GetAncestorsAsync(rows, cancellationToken);

        // Readable parents first, names second: only what the caller may see is ever looked up.
        var parents = rows.Select(row => SearchHitMapper.ParentOf(row, ancestors, readable)).ToList();
        var parentNames = await _entityNames.ResolveAsync(
            parents.Where(p => p is not null).Select(p => p!.Value).Distinct(), cancellationToken);

        var userIds = rows
            .Where(row => row.ResponsibleUserId is not null)
            .Select(row => row.ResponsibleUserId!.Value)
            .Distinct()
            .ToList();
        IReadOnlyDictionary<Guid, string> users = userIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await _userNames.GetDisplayNamesAsync(userIds, cancellationToken);

        return [.. rows.Select((row, i) => SearchHitMapper.ToHit(row, parents[i], parentNames, users, tokens))];
    }
}
