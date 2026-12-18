using Microsoft.AspNetCore.Http;
using Talim.Erp.Web;

namespace Talim.Erp.Web.UnitTests;

/// <summary>
/// The binder exists because the framework binder cannot tell "no bound was requested" from "the bound sent
/// was unparseable" — it answers null to both. For a filter those mean opposite things: the first applies no
/// predicate, the second should refuse the request. Answering null to the second silently widens the result to
/// every row, which is why these cases are pinned rather than assumed.
/// </summary>
public class DateOnlyQueryBinderTests
{
    private static DateOnlyQueryBinder BinderFor(params (string Key, string Value)[] query)
    {
        var context = new DefaultHttpContext();
        context.Request.QueryString = QueryString.Create(
            query.Select(q => new KeyValuePair<string, string?>(q.Key, q.Value)));

        return new DateOnlyQueryBinder(context);
    }

    [Fact]
    public void AbsentParameter_IsNoBound_AndNoError()
    {
        var binder = BinderFor();

        Assert.Null(binder.Bind("to"));
        Assert.False(binder.HasErrors);
    }

    [Fact]
    public void IsoDate_Binds()
    {
        var binder = BinderFor(("to", "2026-07-29"));

        Assert.Equal(new DateOnly(2026, 7, 29), binder.Bind("to"));
        Assert.False(binder.HasErrors);
    }

    /// <summary>A blank form field serialises as `?to=`. Rejecting it would make clearing a filter an error.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyValue_ClearsTheBoundRatherThanFailing(string value)
    {
        var binder = BinderFor(("to", value));

        Assert.Null(binder.Bind("to"));
        Assert.False(binder.HasErrors);
    }

    /// <summary>
    /// The case the framework binder gets wrong. A timestamp is not a date, and answering null to it would
    /// drop the filter and return every row instead of refusing the request.
    /// </summary>
    [Theory]
    [InlineData("2026-07-29T10:00:00Z")]
    [InlineData("2026-07-29T10:00:00+03:00")]
    [InlineData("2026-07-29 10:00:00")]
    public void Timestamp_IsRejectedRatherThanTruncated(string value)
    {
        var binder = BinderFor(("to", value));

        Assert.Null(binder.Bind("to"));
        Assert.True(binder.HasErrors);
    }

    [Theory]
    [InlineData("garbage")]
    [InlineData("2026-13-01")]
    [InlineData("2026-07-32")]
    public void UnparseableValue_IsRejected(string value)
    {
        var binder = BinderFor(("to", value));

        Assert.Null(binder.Bind("to"));
        Assert.True(binder.HasErrors);
    }

    /// <summary>
    /// Parsed with an exact invariant format rather than <c>TryParse</c>, which would accept this and read it
    /// by the server's culture — the same host-dependent behaviour the UTC-day decision rejects elsewhere.
    /// </summary>
    [Fact]
    public void LocaleShapedDate_IsRejectedRatherThanInterpreted()
    {
        var binder = BinderFor(("to", "29/07/2026"));

        Assert.Null(binder.Bind("to"));
        Assert.True(binder.HasErrors);
    }

    /// <summary>Both ends malformed is one round trip, not two.</summary>
    [Fact]
    public void ErrorsAccumulateAcrossBounds()
    {
        var binder = BinderFor(("from", "nope"), ("to", "also-nope"));

        binder.Bind("from");
        binder.Bind("to");

        Assert.True(binder.HasErrors);

        var problem = binder.ToValidationProblem();
        Assert.Equal(["from", "to"], problem.ProblemDetails.Errors.Keys.Order());
    }

    [Fact]
    public void AValidBoundBesideAnInvalidOne_StillReportsTheInvalidOne()
    {
        var binder = BinderFor(("from", "2026-07-29"), ("to", "nope"));

        Assert.Equal(new DateOnly(2026, 7, 29), binder.Bind("from"));
        Assert.Null(binder.Bind("to"));
        Assert.True(binder.HasErrors);
        Assert.Equal(["to"], binder.ToValidationProblem().ProblemDetails.Errors.Keys);
    }
}
