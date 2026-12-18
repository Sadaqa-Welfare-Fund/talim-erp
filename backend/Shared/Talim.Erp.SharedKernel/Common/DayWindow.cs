namespace Talim.Erp.SharedKernel.Common;

/// <summary>
/// Turns a calendar date into the instants that bound it, for filters that ask about days but query columns
/// that store instants.
/// <para>
/// This exists because four list specifications independently expressed the same intent — "records from this
/// day to that day" — and all four expressed it as <c>column &lt;= to</c> against a timestamp. That reads as
/// correct and is not: a caller naming a single day sends midnight on both bounds, the lower bound covers the
/// whole day by accident, and the upper bound matches only <c>00:00:00.000</c>. A one-day window returned an
/// effectively empty page, and a narrower window returning fewer rows is exactly what the caller expected, so
/// nothing surfaced. Restating the corrected arithmetic once per specification would reproduce that failure
/// with better starting values, so it is stated here once instead.
/// </para>
/// <para>
/// Days are UTC days. The bounds carry no timezone and none is inferred — from the caller, the request, or the
/// host. Resolving in host-local time would make the same request return different rows depending on where the
/// process runs, which no test on a single machine can observe. The cost is real and accepted: a caller in
/// UTC+3 asking for "today" gets a window offset from their day by three hours. See
/// <c>openspec/specs/list-date-windows</c>.
/// </para>
/// </summary>
public static class DayWindow
{
    /// <summary>The instant a UTC day begins. Compare inclusively: <c>column &gt;= StartOfDayUtc(from)</c>.</summary>
    public static DateTimeOffset StartOfDayUtc(DateOnly day) =>
        new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    /// <summary>
    /// The instant the <em>next</em> UTC day begins — the exclusive upper bound of <paramref name="day"/>.
    /// Compare with <c>&lt;</c>, never <c>&lt;=</c>.
    /// <para>
    /// Named for the boundary rather than for the last instant of the day because that is what it is, and
    /// because the alternative is a trap. An inclusive bound has to name the final representable instant, which
    /// depends on the stored column's precision: PostgreSQL <c>timestamptz</c> resolves to the microsecond,
    /// .NET <see cref="DateTimeOffset"/> to 100 nanoseconds. A value sitting between the two — reachable when a
    /// timestamp arrives from a source with finer resolution than the bound was built with — lands above an
    /// inclusive bound meant to contain it and is dropped without trace. A half-open window has no such edge
    /// because it never names an endpoint on the inside.
    /// </para>
    /// <para>
    /// Saturates at <see cref="DateTimeOffset.MaxValue"/> rather than overflowing on
    /// <see cref="DateOnly.MaxValue"/>: the last representable day has no successor, and a filter is not the
    /// place to throw over one.
    /// </para>
    /// </summary>
    public static DateTimeOffset EndOfDayExclusiveUtc(DateOnly day) =>
        day == DateOnly.MaxValue ? DateTimeOffset.MaxValue : StartOfDayUtc(day.AddDays(1));

    /// <summary>
    /// <see cref="StartOfDayUtc(DateOnly)"/> for an optional bound. An absent bound leaves that side unbounded,
    /// so the caller keeps a two-line <c>if</c> rather than repeating the null dance per specification.
    /// </summary>
    public static DateTimeOffset? StartOfDayUtc(DateOnly? day) =>
        day is { } d ? StartOfDayUtc(d) : null;

    /// <summary><see cref="EndOfDayExclusiveUtc(DateOnly)"/> for an optional bound.</summary>
    public static DateTimeOffset? EndOfDayExclusiveUtc(DateOnly? day) =>
        day is { } d ? EndOfDayExclusiveUtc(d) : null;
}
