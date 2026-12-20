using Ardalis.Result;
using Ardalis.SmartEnum;

namespace Talim.Erp.Srm.Application.Common.Search;

/// <summary>The types a search asked for, resolved against what the caller may read.</summary>
/// <param name="Selected">Null when no type was named (every readable type); otherwise the named readable types,
/// possibly empty.</param>
/// <param name="Ignored">The named types the caller cannot read.</param>
public sealed record SearchTypeSelectionResult(IReadOnlyCollection<SrmModule>? Selected, IReadOnlyList<SrmModule> Ignored);

/// <summary>
/// The one rule for a search's <c>types</c> (spec §3.2), shared by the page and the palette and by their validators:
/// names match <see cref="SrmModule"/> case-insensitively; an unknown name is a 400 naming the valid ones (a
/// misspelt type that silently narrowed to nothing would read as "no matches"); a known type the caller cannot
/// read is dropped, never an error.
/// </summary>
public static class SearchTypeSelection
{
    private static readonly string ValidTypes = string.Join(", ", SmartEnum<SrmModule>.List.Select(m => m.Name));

    public static bool IsKnown(string? name) =>
        name is not null && SmartEnum<SrmModule>.TryFromName(name, ignoreCase: true, out _);

    /// <summary>The 400 message for <paramref name="names"/>, listing the unknown ones and the valid types.</summary>
    public static string UnknownMessage(IEnumerable<string?> names) =>
        $"Unknown type(s): {string.Join(", ", names.Where(n => !IsKnown(n)))}. Valid types: {ValidTypes}.";

    /// <summary>
    /// No names (null or empty) = no selection (<c>null</c>). Otherwise the named types the caller may read, in
    /// request order without duplicates, and the rest as ignored. When every named type is unreadable the selection
    /// is empty — not null — so nothing is widened to every type. An unknown name is invalid on
    /// <paramref name="identifier"/> (the validators refuse it first; this keeps handlers safe without the pipeline).
    /// </summary>
    public static Result<SearchTypeSelectionResult> Resolve(
        IReadOnlyList<string?>? names, IReadOnlyCollection<SrmModule> readable, string identifier)
    {
        if (names is null or { Count: 0 })
        {
            return Result.Success(new SearchTypeSelectionResult(null, []));
        }

        if (!names.All(IsKnown))
        {
            return Result<SearchTypeSelectionResult>.Invalid(new ValidationError
            {
                Identifier = identifier,
                ErrorMessage = UnknownMessage(names),
            });
        }

        var named = names
            .Select(name => SmartEnum<SrmModule>.FromName(name!, ignoreCase: true))
            .Distinct()
            .ToList();

        return Result.Success(new SearchTypeSelectionResult(
            named.Where(readable.Contains).ToList(),
            named.Where(module => !readable.Contains(module)).ToList()));
    }
}
