using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.SharedKernel.UnitTests.Common;

public class DayWindowTests
{
    [Fact]
    public void StartOfDayUtc_IsMidnightUtc()
    {
        var start = DayWindow.StartOfDayUtc(new DateOnly(2026, 7, 29));

        Assert.Equal(new DateTimeOffset(2026, 7, 29, 0, 0, 0, TimeSpan.Zero), start);
        Assert.Equal(TimeSpan.Zero, start.Offset);
    }

    [Fact]
    public void EndOfDayExclusiveUtc_IsTheNextDaysMidnight()
    {
        var end = DayWindow.EndOfDayExclusiveUtc(new DateOnly(2026, 7, 29));

        Assert.Equal(new DateTimeOffset(2026, 7, 30, 0, 0, 0, TimeSpan.Zero), end);
    }

    /// <summary>
    /// The whole point of the type: a value late in the named day sits inside the half-open window, and the
    /// first instant of the following day sits outside it. This is the shape every list filter relies on.
    /// </summary>
    [Fact]
    public void OneDayWindow_ContainsTheWholeDayAndNothingAfterIt()
    {
        var day = new DateOnly(2026, 7, 29);
        var start = DayWindow.StartOfDayUtc(day);
        var endExclusive = DayWindow.EndOfDayExclusiveUtc(day);

        var firstInstant = new DateTimeOffset(2026, 7, 29, 0, 0, 0, TimeSpan.Zero);
        var lateInTheDay = new DateTimeOffset(2026, 7, 29, 23, 59, 59, TimeSpan.Zero);
        var nextDay = new DateTimeOffset(2026, 7, 30, 0, 0, 0, TimeSpan.Zero);

        Assert.True(firstInstant >= start && firstInstant < endExclusive);
        Assert.True(lateInTheDay >= start && lateInTheDay < endExclusive);
        Assert.False(nextDay < endExclusive);
    }

    /// <summary>
    /// The precision argument from the type's own remarks, made executable: a value finer than a .NET-tick
    /// inclusive bound would still fall inside the half-open one. An inclusive `23:59:59.9999999` bound would
    /// drop this instant; `&lt; next midnight` cannot.
    /// </summary>
    [Fact]
    public void HalfOpenBound_ContainsInstantsFinerThanAnInclusiveBoundCouldName()
    {
        var endExclusive = DayWindow.EndOfDayExclusiveUtc(new DateOnly(2026, 7, 29));
        var lastRepresentableTick = new DateTimeOffset(2026, 7, 30, 0, 0, 0, TimeSpan.Zero).AddTicks(-1);

        Assert.True(lastRepresentableTick < endExclusive);
    }

    /// <summary>
    /// No local timezone is involved, so a day that is 23 or 25 hours long somewhere is still exactly 24 hours
    /// here. Guards against a future refactor reaching for <c>DateTime.Now</c> or a local <c>TimeZoneInfo</c>.
    /// </summary>
    [Theory]
    [InlineData(2026, 3, 29)]  // European DST spring-forward
    [InlineData(2026, 10, 25)] // European DST fall-back
    [InlineData(2026, 11, 1)]  // US DST fall-back
    public void ADayIsAlwaysTwentyFourHours_RegardlessOfLocalDstBoundaries(int year, int month, int day)
    {
        var date = new DateOnly(year, month, day);

        var span = DayWindow.EndOfDayExclusiveUtc(date) - DayWindow.StartOfDayUtc(date);

        Assert.Equal(TimeSpan.FromHours(24), span);
    }

    [Fact]
    public void MaxValueDay_SaturatesRatherThanOverflowing()
    {
        var end = DayWindow.EndOfDayExclusiveUtc(DateOnly.MaxValue);

        Assert.Equal(DateTimeOffset.MaxValue, end);
    }

    [Fact]
    public void MinValueDay_HasAWindow()
    {
        var date = DateOnly.MinValue;

        Assert.True(DayWindow.StartOfDayUtc(date) < DayWindow.EndOfDayExclusiveUtc(date));
    }

    [Fact]
    public void NullableOverloads_AbsentBoundIsNull()
    {
        Assert.Null(DayWindow.StartOfDayUtc((DateOnly?)null));
        Assert.Null(DayWindow.EndOfDayExclusiveUtc((DateOnly?)null));
    }

    [Fact]
    public void NullableOverloads_PresentBoundMatchesTheNonNullableForm()
    {
        var date = new DateOnly(2026, 7, 29);

        Assert.Equal(DayWindow.StartOfDayUtc(date), DayWindow.StartOfDayUtc((DateOnly?)date));
        Assert.Equal(DayWindow.EndOfDayExclusiveUtc(date), DayWindow.EndOfDayExclusiveUtc((DateOnly?)date));
    }
}
