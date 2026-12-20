using Talim.Erp.Srm.Application.Features.Interactions.Queries.GetInteractionFeed;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The feed's paging bounds: the shared ones every paged read honours, plus the one this read has of its own.
/// <para>
/// The depth ceiling exists because the feed is merged rather than served by a single ordered query — page
/// <c>P</c> at size <c>S</c> costs the top <c>P × S</c> rows from every log, so the work grows with depth while
/// the answer stays one page. Refusing beyond a stated depth turns an unbounded cost into a 400 a caller can
/// read.
/// </para>
/// </summary>
public class GetInteractionFeedQueryValidatorTests
{
    private static readonly GetInteractionFeedQueryValidator Validator = new();

    private static bool IsValid(GetInteractionFeedQuery query) => Validator.Validate(query).IsValid;

    [Fact]
    public void The_defaults_are_valid()
    {
        Assert.True(IsValid(new GetInteractionFeedQuery()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_page_number_below_one_is_refused(int pageNumber)
    {
        Assert.False(IsValid(new GetInteractionFeedQuery(PageNumber: pageNumber)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void A_page_size_outside_the_permitted_range_is_refused(int pageSize)
    {
        Assert.False(IsValid(new GetInteractionFeedQuery(PageSize: pageSize)));
    }

    [Fact]
    public void A_page_at_the_maximum_depth_is_allowed()
    {
        // Exactly MaxDepth rows deep — the last page a caller may ask for.
        Assert.True(IsValid(new GetInteractionFeedQuery(PageNumber: 10, PageSize: 100)));
        Assert.Equal(1_000, GetInteractionFeedQuery.MaxDepth);
    }

    [Fact]
    public void A_page_beyond_the_maximum_depth_is_refused_naming_the_page_number()
    {
        var result = Validator.Validate(new GetInteractionFeedQuery(PageNumber: 11, PageSize: 100));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetInteractionFeedQuery.PageNumber));
    }

    /// <summary>The depth is about rows, not pages: a small page size may go much further.</summary>
    [Fact]
    public void The_depth_ceiling_counts_rows_not_pages()
    {
        Assert.True(IsValid(new GetInteractionFeedQuery(PageNumber: 50, PageSize: 20)));
        Assert.False(IsValid(new GetInteractionFeedQuery(PageNumber: 51, PageSize: 20)));
    }

    /// <summary>Computed in long so the multiplication cannot overflow into a negative and slip past the
    /// ceiling — the failure the other paged validators guard their offsets against.</summary>
    [Fact]
    public void A_page_number_large_enough_to_overflow_is_refused()
    {
        Assert.False(IsValid(new GetInteractionFeedQuery(PageNumber: int.MaxValue, PageSize: 100)));
    }

    [Fact]
    public void A_window_whose_end_precedes_its_start_is_refused()
    {
        var now = new DateTimeOffset(2026, 8, 10, 12, 0, 0, TimeSpan.Zero);

        Assert.False(IsValid(new GetInteractionFeedQuery(From: now, To: now.AddDays(-1))));
        Assert.True(IsValid(new GetInteractionFeedQuery(From: now.AddDays(-1), To: now)));

        // Equal bounds are a single instant, not an error.
        Assert.True(IsValid(new GetInteractionFeedQuery(From: now, To: now)));
    }

    /// <summary>Either bound alone is a half-open range and perfectly valid.</summary>
    [Fact]
    public void A_half_open_window_is_valid()
    {
        var now = new DateTimeOffset(2026, 8, 10, 12, 0, 0, TimeSpan.Zero);

        Assert.True(IsValid(new GetInteractionFeedQuery(From: now)));
        Assert.True(IsValid(new GetInteractionFeedQuery(To: now)));
    }
}
