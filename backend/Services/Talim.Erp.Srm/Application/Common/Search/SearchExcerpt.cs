using System.Globalization;
using System.Text;

namespace Talim.Erp.Srm.Application.Common.Search;

/// <summary>
/// Builds the ~160-char excerpt window of a Note/Document body around the first token match. Matching runs on an
/// accent-folded copy (FormD, marks stripped, lowercase) with an index map back to the original, so the window is
/// always cut from — and offsets land on — the text the user sees. No markup; the client highlights the query.
/// </summary>
public static class SearchExcerpt
{
    private const int WindowLength = 160;
    private const int LeadingContext = 40;
    private const string Ellipsis = "…";

    /// <param name="tokens">Already-folded query tokens.</param>
    /// <param name="skipPrefixChars">
    /// Leading characters that are displayed elsewhere (a note's 120-char title). A match inside them starts the
    /// window right after instead.
    /// </param>
    public static string? Build(string? body, IReadOnlyList<string> tokens, int skipPrefixChars = 0)
    {
        if (string.IsNullOrEmpty(body))
        {
            return null;
        }

        var skip = Math.Clamp(skipPrefixChars, 0, body.Length);
        var (folded, map) = Fold(body);

        // Only the body counts: a hit inside the skipped prefix (the title) must not mask a later body hit.
        var searchFrom = map.FindIndex(o => o >= skip);
        if (searchFrom < 0)
        {
            return null;
        }

        var matchFolded = -1;
        var matchFoldedLength = 0;
        foreach (var token in tokens)
        {
            if (token.Length == 0)
            {
                continue;
            }

            var at = folded.IndexOf(token, searchFrom, StringComparison.Ordinal);
            if (at >= 0 && (matchFolded < 0 || at < matchFolded))
            {
                matchFolded = at;
                matchFoldedLength = token.Length;
            }
        }

        var hasMatch = matchFolded >= 0;
        var matchStart = hasMatch ? map[matchFolded] : 0;
        var matchEnd = hasMatch ? map[matchFolded + matchFoldedLength - 1] + 1 : 0;

        int start;
        if (!hasMatch || matchStart < skip)
        {
            start = skip;
            hasMatch = false;
        }
        else
        {
            start = Math.Max(skip, matchStart - LeadingContext);
        }

        start = AlignStart(body, start, hasMatch ? matchStart : body.Length);
        var end = AlignEnd(body, start, hasMatch ? matchEnd : start);

        var slice = body.AsSpan(start, end - start);
        var trimmed = slice.Trim();
        if (trimmed.Length == 0)
        {
            return null;
        }

        var from = start + (slice.Length - slice.TrimStart().Length);
        var to = from + trimmed.Length;

        // No leading ellipsis when only whitespace separates the window from the skipped title (shown separately).
        var leadingCut = from > 0 && !(skip > 0 && from >= skip && body.AsSpan(skip, from - skip).IsWhiteSpace());
        var trailingCut = !body.AsSpan(to).IsWhiteSpace();

        return (leadingCut ? Ellipsis : "") + trimmed.ToString() + (trailingCut ? Ellipsis : "");
    }

    // Letters Postgres unaccent maps but FormD does not decompose.
    private static readonly Dictionary<char, string> Expansions = new()
    {
        ['ß'] = "ss", ['æ'] = "ae", ['œ'] = "oe", ['ø'] = "o", ['ł'] = "l", ['đ'] = "d",
    };

    private static (string Folded, List<int> Map) Fold(string text)
    {
        var folded = new StringBuilder(text.Length);
        var map = new List<int>(text.Length);

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (ch < 0x80)
            {
                folded.Append(char.ToLowerInvariant(ch));
                map.Add(i);
                continue;
            }

            if (Expansions.TryGetValue(char.ToLowerInvariant(ch), out var expansion))
            {
                foreach (var e in expansion)
                {
                    folded.Append(e);
                    map.Add(i);
                }

                continue;
            }

            // Decompose one UTF-16 unit at a time; surrogate halves pass through untouched so indices stay aligned.
            var piece = char.IsSurrogate(text[i]) ? text[i].ToString() : text[i].ToString().Normalize(NormalizationForm.FormD);
            foreach (var c in piece)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }

                folded.Append(char.ToLowerInvariant(c));
                map.Add(i);
            }
        }

        return (folded.ToString(), map);
    }

    // Move a mid-word start forward to the next word, but never past `limit` (the match we must keep).
    private static int AlignStart(string body, int start, int limit)
    {
        if (start <= 0 || start >= body.Length || char.IsWhiteSpace(body[start - 1]) || char.IsWhiteSpace(body[start]))
        {
            return start;
        }

        var next = start;
        while (next < body.Length && !char.IsWhiteSpace(body[next]))
        {
            next++;
        }

        return next >= limit || next >= body.Length ? Math.Min(start, limit) : next + 1;
    }

    // Cut at WindowLength, backing up to the last whitespace, but never before `minEnd` (the end of the match).
    private static int AlignEnd(string body, int start, int minEnd)
    {
        var end = Math.Min(body.Length, start + WindowLength);
        if (end >= body.Length || char.IsWhiteSpace(body[end]))
        {
            return end;
        }

        var cut = end;
        while (cut > start && !char.IsWhiteSpace(body[cut - 1]))
        {
            cut--;
        }

        return cut > start && cut >= minEnd ? cut : end;
    }
}
