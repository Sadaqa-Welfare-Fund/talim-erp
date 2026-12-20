namespace Talim.Erp.Srm.Application.Common.Search;

/// <summary>One whitespace-separated piece of the normalised query. Short tokens match word starts only.</summary>
public sealed record SearchToken(string Text, bool IsShort)
{
    /// <summary>The token's longest run of letters/digits (<see cref="SearchTokenizer.Strength"/>).</summary>
    public int Strength => SearchTokenizer.Strength(Text);
}

/// <summary>
/// Splits already-normalised query text (lowercase, unaccented — done by Postgres, not here) into tokens.
/// Strength is the longest run of letters/digits: 0 drops the token, 1–2 is short, 3+ is long.
/// </summary>
public static class SearchTokenizer
{
    private const int ShortMaxRun = 2;

    public static IReadOnlyList<SearchToken> Tokenize(string normalized)
    {
        var tokens = new List<SearchToken>();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return tokens;
        }

        foreach (var text in normalized.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var run = Strength(text);
            if (run == 0)
            {
                continue;
            }

            tokens.Add(new SearchToken(text, run <= ShortMaxRun));
        }

        return tokens;
    }

    /// <summary>The longest run of letters/digits in <paramref name="text"/>: the one measure of how much a token
    /// can match (0 drops it, 1–2 is short, 3+ is long; the palette's minimum is read against it too).</summary>
    public static int Strength(string text)
    {
        int longest = 0, current = 0;
        foreach (var c in text)
        {
            current = char.IsLetterOrDigit(c) ? current + 1 : 0;
            longest = Math.Max(longest, current);
        }

        return longest;
    }
}
