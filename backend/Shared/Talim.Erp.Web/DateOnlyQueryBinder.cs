using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Talim.Erp.Web;

/// <summary>
/// Binds date-typed query parameters, distinguishing "absent" from "present and unparseable".
/// <para>
/// The framework binder does not make that distinction. A parameter declared optional and given a value it
/// cannot parse — <c>?dueTo=2026-07-29T10:00:00Z</c>, <c>?dueTo=garbage</c> — binds to <c>null</c> and the
/// request succeeds. For a filter, <c>null</c> means "no bound", so a malformed date does not narrow the
/// result: it removes the filter and returns <em>everything</em>. That is a worse outcome than the
/// end-of-day defect this binder was introduced alongside, and it is equally silent — the caller gets 200 and
/// a page of plausible rows.
/// </para>
/// <para>
/// So the raw query string is consulted directly: a key that is present and non-empty but did not parse is a
/// validation error naming the field, per <c>list-date-windows</c>. Errors accumulate rather than
/// short-circuiting on the first one, so a caller who malformed both ends of a window is told about both
/// instead of discovering them one round-trip at a time.
/// </para>
/// </summary>
public sealed class DateOnlyQueryBinder(HttpContext httpContext)
{
    private const string Message =
        "Must be a date in the form YYYY-MM-DD. This filter selects whole UTC days, so it takes no time component.";

    private readonly Dictionary<string, string[]> _errors = [];

    /// <summary>True when any bound parameter was present but unparseable.</summary>
    public bool HasErrors => _errors.Count > 0;

    /// <summary>
    /// The value of <paramref name="name"/>, or null when it was omitted or left empty. A present-but-invalid
    /// value also yields null, and records an error — check <see cref="HasErrors"/> before using the result.
    /// </summary>
    public DateOnly? Bind(string name)
    {
        if (!httpContext.Request.Query.TryGetValue(name, out var raw))
        {
            return null;
        }

        var value = raw.ToString();

        // An empty value is an omitted one. `?dueTo=` is what a form serialises when its field is blank, and
        // rejecting it would make clearing a filter an error.
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        // Exact format, invariant culture: `DateOnly.TryParse` would accept locale-shaped inputs such as
        // `29/07/2026`, whose meaning depends on the server's culture. A query parameter has no culture.
        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return parsed;
        }

        _errors[name] = [Message];
        return null;
    }

    /// <summary>The accumulated failures as an RFC7807 validation problem. Call only when <see cref="HasErrors"/>.</summary>
    public ValidationProblem ToValidationProblem() => TypedResults.ValidationProblem(_errors);
}
