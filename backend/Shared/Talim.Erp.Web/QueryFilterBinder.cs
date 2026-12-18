using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Talim.Erp.Web;

/// <summary>
/// Binds instant- and id-typed query parameters, distinguishing "absent" from "present and unparseable".
/// <para>
/// The same defect <see cref="DateOnlyQueryBinder"/> exists for, in the two other shapes a filter takes.
/// <c>Query&lt;T&gt;(name, isRequired: false)</c> disables the automatic validation error and answers
/// <c>null</c> to anything it could not retrieve, so <c>?from=garbage</c> and <c>?actorUserId=abc</c> bind to
/// <c>null</c>. For a filter <c>null</c> means "no bound" and "no actor", so a malformed value does not narrow
/// the result: it removes the filter and returns <em>everything</em>, with a 200 and a plausible page. On an
/// audit feed that is worse than an error — a page of every actor's activity presented as one actor's.
/// </para>
/// <para>
/// So the raw query string is consulted directly, and the three cases the framework binder collapses into one
/// are kept apart: absent is no filter, present-but-empty is a cleared filter field, present-but-unparseable is
/// a validation error naming the field. Errors accumulate rather than short-circuiting, so a caller who
/// malformed both ends of a window is told about both instead of discovering them one round trip at a time.
/// </para>
/// <para>
/// This is a sibling of <see cref="DateOnlyQueryBinder"/> rather than a replacement: that one binds whole UTC
/// days per <c>list-date-windows</c>, this one binds instants, which is what a feed ordered by occurrence takes.
/// </para>
/// </summary>
public sealed class QueryFilterBinder(HttpContext httpContext)
{
    private const string InstantMessage =
        "Must be an ISO 8601 timestamp, for example 2026-07-29T10:00:00Z. A value without an offset is read as UTC.";

    private const string GuidMessage = "Must be a GUID.";

    private readonly Dictionary<string, string[]> _errors = [];

    /// <summary>True when any bound parameter was present but unparseable.</summary>
    public bool HasErrors => _errors.Count > 0;

    /// <summary>
    /// The instant at <paramref name="name"/>, normalised to UTC, or null when it was omitted or left empty. A
    /// present-but-invalid value also yields null and records an error — check <see cref="HasErrors"/> before
    /// using the result.
    /// </summary>
    public DateTimeOffset? BindInstant(string name) => Bind<DateTimeOffset>(
        name,
        InstantMessage,
        // Invariant culture for the same reason the date binder parses exactly: a query parameter has no
        // culture, and TryParse under the server's would read `29/07/2026` by the host's locale. AssumeUniversal
        // with AdjustToUniversal makes an offsetless value UTC rather than the server's timezone, so the same
        // request means the same instant wherever it lands. Not TryParseExact: the round-trip format takes seven
        // fractional digits and `Date.toISOString()` sends three, so an exact format would reject every browser.
        value => DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parsed)
            ? parsed
            : null);

    /// <summary>
    /// The id at <paramref name="name"/>, or null when it was omitted or left empty. A present-but-invalid value
    /// also yields null and records an error — check <see cref="HasErrors"/> before using the result.
    /// </summary>
    public Guid? BindGuid(string name) => Bind<Guid>(
        name,
        GuidMessage,
        value => Guid.TryParse(value, CultureInfo.InvariantCulture, out var parsed) ? parsed : null);

    /// <summary>The accumulated failures as an RFC7807 validation problem. Call only when <see cref="HasErrors"/>.</summary>
    public ValidationProblem ToValidationProblem() => TypedResults.ValidationProblem(_errors);

    private T? Bind<T>(string name, string message, Func<string, T?> parse) where T : struct
    {
        if (!httpContext.Request.Query.TryGetValue(name, out var raw))
        {
            return null;
        }

        var value = raw.ToString();

        // An empty value is an omitted one. `?from=` is what a form serialises when its field is blank, and
        // rejecting it would make clearing a filter an error.
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (parse(value) is { } parsed)
        {
            return parsed;
        }

        _errors[name] = [message];
        return null;
    }
}
