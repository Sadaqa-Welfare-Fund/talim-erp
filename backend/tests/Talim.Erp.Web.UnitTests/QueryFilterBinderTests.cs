using Microsoft.AspNetCore.Http;
using Talim.Erp.Web;

namespace Talim.Erp.Web.UnitTests;

/// <summary>
/// The instant and id counterparts of <see cref="DateOnlyQueryBinderTests"/>, and for the same reason: the
/// framework binder answers null both to "no filter was requested" and to "the filter sent was unparseable".
/// For a filter those mean opposite things, and answering null to the second widens the result to every row
/// rather than refusing the request, so the cases are pinned rather than assumed.
/// </summary>
public class QueryFilterBinderTests
{
    private static QueryFilterBinder BinderFor(params (string Key, string Value)[] query)
    {
        var context = new DefaultHttpContext();
        context.Request.QueryString = QueryString.Create(
            query.Select(q => new KeyValuePair<string, string?>(q.Key, q.Value)));

        return new QueryFilterBinder(context);
    }

    [Fact]
    public void AbsentInstant_IsNoBound_AndNoError()
    {
        var binder = BinderFor();

        Assert.Null(binder.BindInstant("from"));
        Assert.False(binder.HasErrors);
    }

    [Fact]
    public void AbsentGuid_IsNoFilter_AndNoError()
    {
        var binder = BinderFor();

        Assert.Null(binder.BindGuid("actorUserId"));
        Assert.False(binder.HasErrors);
    }

    /// <summary>The shape `Date.toISOString()` sends: three fractional digits and a `Z`.</summary>
    [Fact]
    public void BrowserIsoTimestamp_Binds()
    {
        var binder = BinderFor(("from", "2026-07-29T10:00:00.000Z"));

        Assert.Equal(new DateTimeOffset(2026, 7, 29, 10, 0, 0, TimeSpan.Zero), binder.BindInstant("from"));
        Assert.False(binder.HasErrors);
    }

    /// <summary>An explicit offset is honoured and normalised, so the bound is the instant the caller meant.</summary>
    [Fact]
    public void OffsetTimestamp_IsNormalisedToUtc()
    {
        var binder = BinderFor(("from", "2026-07-29T13:00:00+03:00"));

        var bound = binder.BindInstant("from");

        Assert.Equal(new DateTimeOffset(2026, 7, 29, 10, 0, 0, TimeSpan.Zero), bound);
        Assert.Equal(TimeSpan.Zero, bound!.Value.Offset);
        Assert.False(binder.HasErrors);
    }

    /// <summary>
    /// A value with no offset is read as UTC rather than the server's timezone, so the same request means the
    /// same instant wherever it is deployed.
    /// </summary>
    [Fact]
    public void OffsetlessTimestamp_IsReadAsUtc_NotServerLocal()
    {
        var binder = BinderFor(("from", "2026-07-29T10:00:00"));

        Assert.Equal(new DateTimeOffset(2026, 7, 29, 10, 0, 0, TimeSpan.Zero), binder.BindInstant("from"));
        Assert.False(binder.HasErrors);
    }

    /// <summary>A blank form field serialises as `?from=`. Rejecting it would make clearing a filter an error.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyInstant_ClearsTheBoundRatherThanFailing(string value)
    {
        var binder = BinderFor(("from", value));

        Assert.Null(binder.BindInstant("from"));
        Assert.False(binder.HasErrors);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyGuid_ClearsTheFilterRatherThanFailing(string value)
    {
        var binder = BinderFor(("actorUserId", value));

        Assert.Null(binder.BindGuid("actorUserId"));
        Assert.False(binder.HasErrors);
    }

    /// <summary>
    /// The case the framework binder gets wrong. Answering null here would drop the bound and return every row
    /// instead of refusing the request.
    /// </summary>
    [Theory]
    [InlineData("garbage")]
    [InlineData("2026-13-01T00:00:00Z")]
    [InlineData("2026-07-32T00:00:00Z")]
    public void UnparseableInstant_IsRejected(string value)
    {
        var binder = BinderFor(("from", value));

        Assert.Null(binder.BindInstant("from"));
        Assert.True(binder.HasErrors);
    }

    /// <summary>
    /// An unreadable actor is the sharper version of the same defect: null means "no actor filter", so the feed
    /// would answer with everybody's activity under the heading of one person's.
    /// </summary>
    [Theory]
    [InlineData("abc")]
    [InlineData("00000000-0000-0000-0000-00000000000")]
    public void UnparseableGuid_IsRejected(string value)
    {
        var binder = BinderFor(("actorUserId", value));

        Assert.Null(binder.BindGuid("actorUserId"));
        Assert.True(binder.HasErrors);
    }

    /// <summary>
    /// Parsed under the invariant culture, so a locale-shaped value is not read by whatever culture the host
    /// happens to run under — the same host-dependent behaviour the date binder rejects.
    /// </summary>
    [Fact]
    public void LocaleShapedDate_IsRejectedRatherThanInterpreted()
    {
        var binder = BinderFor(("from", "29/07/2026 10:00"));

        Assert.Null(binder.BindInstant("from"));
        Assert.True(binder.HasErrors);
    }

    /// <summary>Both ends malformed is one round trip, not two.</summary>
    [Fact]
    public void ErrorsAccumulateAcrossBounds()
    {
        var binder = BinderFor(("from", "nope"), ("to", "also-nope"));

        binder.BindInstant("from");
        binder.BindInstant("to");

        Assert.True(binder.HasErrors);
        Assert.Equal(["from", "to"], binder.ToValidationProblem().ProblemDetails.Errors.Keys.Order());
    }

    /// <summary>And so is a malformed window beside a malformed actor, which the two binds share a report for.</summary>
    [Fact]
    public void ErrorsAccumulateAcrossKinds()
    {
        var binder = BinderFor(("from", "nope"), ("actorUserId", "abc"));

        binder.BindInstant("from");
        binder.BindGuid("actorUserId");

        Assert.Equal(
            ["actorUserId", "from"],
            binder.ToValidationProblem().ProblemDetails.Errors.Keys.Order());
    }

    [Fact]
    public void AValidBoundBesideAnInvalidOne_StillReportsTheInvalidOne()
    {
        var binder = BinderFor(("from", "2026-07-29T00:00:00Z"), ("to", "nope"));

        Assert.Equal(new DateTimeOffset(2026, 7, 29, 0, 0, 0, TimeSpan.Zero), binder.BindInstant("from"));
        Assert.Null(binder.BindInstant("to"));
        Assert.True(binder.HasErrors);
        Assert.Equal(["to"], binder.ToValidationProblem().ProblemDetails.Errors.Keys);
    }
}
