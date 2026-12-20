using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeCalendar;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The calendar window: both bounds required, a non-empty half-open range, and at most 62 days — a month with
/// slack, and the only bound on a read that has no paging.
/// </summary>
public class GetMeCalendarQueryValidatorTests
{
    private static readonly GetMeCalendarQueryValidator Validator = new();

    private static readonly DateTimeOffset From = new(2026, 11, 30, 21, 0, 0, TimeSpan.Zero);

    private static GetMeCalendarQuery Query(DateTimeOffset? from, DateTimeOffset? to) =>
        new(from, to, [SrmModule.Tasks]);

    [Fact]
    public void A_month_is_valid()
    {
        Assert.True(Validator.Validate(Query(From, From.AddDays(31))).IsValid);
    }

    [Fact]
    public void A_missing_from_is_refused_naming_from()
    {
        var result = Validator.Validate(Query(null, From.AddDays(31)));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetMeCalendarQuery.From));
    }

    [Fact]
    public void A_missing_to_is_refused_naming_to()
    {
        var result = Validator.Validate(Query(From, null));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(GetMeCalendarQuery.To));
    }

    [Fact]
    public void Both_bounds_missing_is_refused()
    {
        Assert.False(Validator.Validate(Query(null, null)).IsValid);
    }

    [Fact]
    public void From_equal_to_to_is_refused()
    {
        Assert.False(Validator.Validate(Query(From, From)).IsValid);
    }

    [Fact]
    public void From_after_to_is_refused()
    {
        Assert.False(Validator.Validate(Query(From, From.AddDays(-1))).IsValid);
    }

    /// <summary>The order is on the instant, not the wall clock: the same moment in another offset is equal.</summary>
    [Fact]
    public void The_same_instant_in_another_offset_is_still_empty()
    {
        var sameMoment = From.ToOffset(TimeSpan.FromHours(3));

        Assert.False(Validator.Validate(Query(From, sameMoment)).IsValid);
    }

    [Fact]
    public void A_span_of_exactly_62_days_is_allowed()
    {
        Assert.True(Validator.Validate(Query(From, From.AddDays(GetMeCalendarQuery.MaxSpanDays))).IsValid);
        Assert.Equal(62, GetMeCalendarQuery.MaxSpanDays);
    }

    [Fact]
    public void A_span_over_62_days_is_refused()
    {
        Assert.False(Validator.Validate(Query(From, From.AddDays(62).AddTicks(1))).IsValid);
    }
}
