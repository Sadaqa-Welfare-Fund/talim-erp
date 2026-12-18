using Talim.Erp.Srm.Application.Common.Search;

namespace Talim.Erp.Srm.Application.UnitTests.Search;

public class SearchTokenizerTests
{
    [Fact]
    public void Tokenize_splits_on_whitespace_and_marks_long_tokens()
    {
        var tokens = SearchTokenizer.Tokenize("agua  garissa");

        Assert.Equal(new[] { "agua", "garissa" }, tokens.Select(t => t.Text));
        Assert.All(tokens, t => Assert.False(t.IsShort));
    }

    [Theory]
    [InlineData("ke")]
    [InlineData("7")]
    public void Tokenize_marks_one_and_two_char_runs_as_short(string input)
    {
        var token = Assert.Single(SearchTokenizer.Tokenize(input));

        Assert.True(token.IsShort);
    }

    [Theory]
    [InlineData("--")]
    [InlineData("  ")]
    [InlineData("")]
    [InlineData("% _ -")]
    public void Tokenize_drops_tokens_without_alphanumerics(string input)
    {
        Assert.Empty(SearchTokenizer.Tokenize(input));
    }

    [Fact]
    public void Tokenize_strength_is_the_longest_alphanumeric_run()
    {
        var token = Assert.Single(SearchTokenizer.Tokenize("a%b"));

        Assert.Equal("a%b", token.Text);
        Assert.True(token.IsShort);
    }

    [Fact]
    public void Tokenize_treats_a_code_with_a_long_run_as_long()
    {
        var token = Assert.Single(SearchTokenizer.Tokenize("2026-wash"));

        Assert.False(token.IsShort);
    }

    [Fact]
    public void Tokenize_mixes_short_and_long_and_drops_punctuation()
    {
        var tokens = SearchTokenizer.Tokenize("wash ke --");

        Assert.Equal(new[] { "wash", "ke" }, tokens.Select(t => t.Text));
        Assert.Equal(new[] { false, true }, tokens.Select(t => t.IsShort));
    }

    [Theory]
    [InlineData("2026-wash", 4)]
    [InlineData("k-e", 1)]
    [InlineData("ke", 2)]
    [InlineData("0712", 4)]
    public void A_tokens_strength_is_its_longest_letter_or_digit_run(string text, int strength)
    {
        var token = Assert.Single(SearchTokenizer.Tokenize(text));

        Assert.Equal(strength, token.Strength);
        Assert.Equal(strength, SearchTokenizer.Strength(text));
    }
}
