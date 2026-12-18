using Talim.Erp.Srm.Application.Common.Search;

namespace Talim.Erp.Srm.Application.UnitTests.Search;

public class SearchExcerptTests
{
    private static string Filler(int words) => string.Join(' ', Enumerable.Repeat("lorem", words));

    [Fact]
    public void Build_returns_null_for_null_or_empty_body()
    {
        Assert.Null(SearchExcerpt.Build(null, ["a"]));
        Assert.Null(SearchExcerpt.Build("", ["a"]));
    }

    [Fact]
    public void Build_short_body_is_returned_whole_without_ellipses()
    {
        Assert.Equal("Water pump repaired", SearchExcerpt.Build("Water pump repaired", ["pump"]));
    }

    [Fact]
    public void Build_match_in_the_middle_windows_around_it_with_ellipses()
    {
        var body = $"{Filler(60)} borehole {Filler(60)}";

        var excerpt = SearchExcerpt.Build(body, ["borehole"])!;

        Assert.StartsWith("…", excerpt);
        Assert.EndsWith("…", excerpt);
        Assert.Contains("borehole", excerpt);
        Assert.InRange(excerpt.Length, 100, 162);
    }

    [Fact]
    public void Build_cuts_on_word_boundaries()
    {
        var body = $"{Filler(60)} borehole {Filler(60)}";

        var excerpt = SearchExcerpt.Build(body, ["borehole"])!.Trim('…').Trim();

        Assert.All(excerpt.Split(' '), w => Assert.True(w == "lorem" || w == "borehole", w));
    }

    [Fact]
    public void Build_matches_accent_insensitively_and_returns_original_text()
    {
        var body = $"{Filler(60)} Água potável {Filler(60)}";

        var excerpt = SearchExcerpt.Build(body, ["agua"])!;

        Assert.Contains("Água potável", excerpt);
    }

    [Fact]
    public void Build_offsets_land_on_original_text_for_a_decomposed_body()
    {
        var decomposed = string.Concat(Enumerable.Repeat("e\u0301", 10));
        var body = $"{Filler(60)} {decomposed} target {Filler(60)}";

        var excerpt = SearchExcerpt.Build(body, ["target"])!;

        Assert.Contains("target", excerpt);
        Assert.Contains("e\u0301", excerpt);
    }

    [Fact]
    public void Build_folds_letters_unaccent_expands()
    {
        var body = $"{Filler(60)} Straße {Filler(60)}";

        Assert.Contains("Straße", SearchExcerpt.Build(body, ["strasse"])!);
    }

    [Fact]
    public void Build_body_not_longer_than_skip_is_null()
    {
        Assert.Null(SearchExcerpt.Build("short", ["short"], skipPrefixChars: 5));
        Assert.Null(SearchExcerpt.Build("short", ["short"], skipPrefixChars: 50));
    }

    [Fact]
    public void Build_whitespace_only_body_is_null()
    {
        Assert.Null(SearchExcerpt.Build("   \n ", ["a"]));
    }

    [Fact]
    public void Build_empty_token_is_ignored()
    {
        Assert.Contains("pump", SearchExcerpt.Build("Water pump", ["", "pump"])!);
    }

    [Fact]
    public void Build_match_exactly_at_the_skip_boundary_starts_there_without_ellipsis()
    {
        var body = "Title here borehole works " + Filler(60);

        var excerpt = SearchExcerpt.Build(body, ["borehole"], skipPrefixChars: 11)!;

        Assert.StartsWith("borehole works", excerpt);
    }

    [Fact]
    public void Build_title_only_token_does_not_mask_a_body_token()
    {
        var title = "Borehole visit ";
        var body = title + Filler(80) + " pump " + Filler(80);

        var excerpt = SearchExcerpt.Build(body, ["borehole", "pump"], skipPrefixChars: title.Length)!;

        Assert.Contains("pump", excerpt);
        Assert.DoesNotContain("Borehole", excerpt);
    }

    [Fact]
    public void Build_no_trailing_ellipsis_when_only_whitespace_remains()
    {
        Assert.Equal("Water pump", SearchExcerpt.Build("Water pump   \n", ["pump"]));
    }

    [Fact]
    public void Build_no_match_starts_at_the_beginning()
    {
        var body = Filler(100);

        var excerpt = SearchExcerpt.Build(body, ["zzz"])!;

        Assert.StartsWith("lorem", excerpt);
        Assert.EndsWith("…", excerpt);
        Assert.InRange(excerpt.Length, 100, 162);
    }

    [Fact]
    public void Build_uses_the_earliest_match_among_all_tokens()
    {
        var body = $"{Filler(5)} first {Filler(80)} second {Filler(5)}";

        var excerpt = SearchExcerpt.Build(body, ["second", "first"])!;

        Assert.Contains("first", excerpt);
    }

    [Fact]
    public void Build_match_inside_the_skipped_prefix_starts_the_window_after_it()
    {
        var title = "Borehole visit" + new string(' ', 5);
        var body = title + "Body text that follows the title and is not the title. " + Filler(60);

        var excerpt = SearchExcerpt.Build(body, ["borehole"], skipPrefixChars: title.Length)!;

        Assert.DoesNotContain("Borehole", excerpt);
        Assert.StartsWith("Body text", excerpt);
    }

    [Fact]
    public void Build_match_after_the_skipped_prefix_is_unaffected()
    {
        var title = new string('t', 20) + " ";
        var body = title + Filler(60) + " borehole " + Filler(60);

        var excerpt = SearchExcerpt.Build(body, ["borehole"], skipPrefixChars: title.Length)!;

        Assert.Contains("borehole", excerpt);
    }
}
