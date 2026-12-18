using Ardalis.Specification;

namespace Talim.Erp.Srm.Domain.Common;

/// <summary>
/// What narrows a cross-parent read of an activity log: an occurrence window, an acting user, an action code.
/// Every value is optional, and an absent one narrows nothing.
/// <para>
/// <strong>One filter for the five logs, and that is the point.</strong> A feed composing logs that filter by
/// subtly different rules reports a total describing nothing, and the drift would not surface as a failure — it
/// would surface as a number nobody can reproduce. So the rules live here, applied through
/// <see cref="ApplyTo{T}"/>, and each log's specification supplies only its own ordering and bound.
/// </para>
/// <para>
/// <strong>Filters are applied before the row limit, in the database.</strong> A cross-parent read is bounded to
/// the most recent N rows; narrowing after that bound would answer "the most recent N rows, of which some match"
/// — so a log whose recent rows all fall outside the window would report nothing while holding matching rows
/// just below the cut. <c>Where</c> before <c>Take</c> is what makes the answer the one the caller asked for.
/// </para>
/// </summary>
/// <param name="From">Inclusive lower bound on <see cref="IActivityLogEntry.OccurredOnUtc"/>.</param>
/// <param name="To">Inclusive upper bound on <see cref="IActivityLogEntry.OccurredOnUtc"/>.</param>
/// <param name="ActorUserId">The acting user's canonical local id. Matched against the audit stamp.</param>
/// <param name="Action">The exact action code. Not a prefix and not a search — the codes are a closed
/// vocabulary the logs write, so anything looser would match by accident.</param>
public sealed record ActivityFeedFilter(
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    Guid? ActorUserId = null,
    string? Action = null)
{
    /// <summary>A filter that narrows nothing — the cross-parent read's default.</summary>
    public static readonly ActivityFeedFilter None = new();

    /// <summary>
    /// The acting user as it appears in the audit column, or <c>null</c> when no actor was asked for.
    /// <para>
    /// <c>CreatedBy</c> is a <c>string?</c> written by <c>ICurrentUserProvider</c>, which stamps
    /// <c>LocalUserId?.ToString()</c> — the canonical lowercase, hyphenated form. Matching therefore compares
    /// against that same form rather than casting the column, which keeps the comparison an indexable equality
    /// instead of a per-row conversion. It is the same contract <c>ActivityActorNameResolver</c> reads the
    /// column under: it holds a local user UUID or nothing, and nothing else writes it.
    /// </para>
    /// </summary>
    public string? ActorStamp => ActorUserId?.ToString();

    /// <summary>The action code with surrounding blanks removed, or <c>null</c> when none was asked for. A blank
    /// string is treated as absent: a caller sending an empty box on a form means "no filter", not "match the
    /// rows whose action is empty" — of which there are none, the column being required.</summary>
    public string? NormalizedAction => string.IsNullOrWhiteSpace(Action) ? null : Action.Trim();

    /// <summary>
    /// Applies the filter's criteria to a log's specification. Ordering and the row bound are left to the caller:
    /// they differ per log only in the entity they name, and keeping them out of here keeps this purely about
    /// what a row must satisfy to be included.
    /// <para>
    /// Criteria-only by design, which is what lets one specification serve both the bounded read and the exact
    /// count: Ardalis evaluates a count against criteria alone, ignoring paging and ordering.
    /// </para>
    /// </summary>
    public ISpecificationBuilder<T> ApplyTo<T>(ISpecificationBuilder<T> query)
        where T : class, IActivityLogEntry
    {
        if (From is { } from)
        {
            query = query.Where(log => log.OccurredOnUtc >= from);
        }

        if (To is { } to)
        {
            query = query.Where(log => log.OccurredOnUtc <= to);
        }

        if (ActorStamp is { } actor)
        {
            query = query.Where(log => log.CreatedBy == actor);
        }

        if (NormalizedAction is { } action)
        {
            query = query.Where(log => log.Action == action);
        }

        return query;
    }
}
