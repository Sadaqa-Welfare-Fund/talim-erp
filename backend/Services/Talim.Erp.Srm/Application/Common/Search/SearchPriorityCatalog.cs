using Ardalis.SmartEnum;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Tasks.Enums;

namespace Talim.Erp.Srm.Application.Common.Search;

/// <summary>
/// The priorities the <c>priority</c> field accepts, in stored spelling with their display names: the union of
/// <see cref="ProjectPriority"/> and <see cref="TaskItemPriority"/> (Projects' members and labels first). Projects
/// and Tasks share the names today; the union guards against one gaining a member alone. The filter parser and the
/// field descriptions both read it, so they cannot disagree.
/// </summary>
public static class SearchPriorityCatalog
{
    public static IReadOnlyList<SearchNamedValue> Priorities { get; } =
    [
        .. SmartEnum<ProjectPriority>.List.OrderBy(p => p.Value).Select(p => new SearchNamedValue(p.Name, p.DisplayName))
            .Concat(SmartEnum<TaskItemPriority>.List.OrderBy(p => p.Value)
                .Select(p => new SearchNamedValue(p.Name, p.DisplayName)))
            .DistinctBy(p => p.Name, StringComparer.Ordinal),
    ];

    /// <summary>The priority names alone, in the same order.</summary>
    public static IReadOnlyList<string> Names { get; } = [.. Priorities.Select(p => p.Name)];
}
