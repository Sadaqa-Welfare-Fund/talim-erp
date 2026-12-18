using System.Linq.Expressions;

namespace Talim.Erp.SharedKernel.Common;

/// <summary>
/// Composes the owner filters of a polymorphic-owner list into one predicate, for aggregates that name
/// <em>exactly one</em> owner out of several nullable id columns.
/// <para>
/// This exists because three list specifications independently expressed the same intent — "the records owned
/// by any of the things the caller named" — and all three expressed it as one <c>Where</c> per owner kind.
/// Ardalis accumulates criteria as a conjunction, so naming two kinds asked for a record with two owners, which
/// the aggregates forbid on every row. The query was unsatisfiable by construction and returned nothing for any
/// data; an empty page reads as "no matches", so nothing surfaced. Restating the composition once per
/// specification is what produced three copies of that, so it is stated here instead — the same reasoning, and
/// the same location, as <see cref="DayWindow"/>.
/// </para>
/// <para>
/// <strong>Named for the owner group, not for disjunction in general.</strong> The OR follows from the
/// exactly-one-owner invariant rather than from a preference, and it is not an invitation to widen filters that
/// can legitimately hold together — a document really can be of one type <em>and</em> uploaded by one person, so
/// those keep their own <c>Where</c> and keep ANDing.
/// </para>
/// </summary>
public static class OwnerFilter
{
    /// <summary>
    /// Folds the owner kinds the caller <em>named</em> into a single OR predicate, or returns <c>null</c> when
    /// they named none — in which case the caller emits no owner criterion at all and the list stays unfiltered
    /// by owner.
    /// <para>
    /// A kind whose id set is absent or empty contributes no disjunct. That is the property most worth having
    /// here rather than at each call site: an unnamed kind must neither widen the result nor restrict it, and a
    /// caller writing the guard by hand can drop it and turn "not asked about" into "matches nothing".
    /// </para>
    /// <para>
    /// Folding with one predicate returns that predicate's meaning unchanged, which is what keeps every
    /// single-kind request answering exactly as it did before any of this existed.
    /// </para>
    /// </summary>
    /// <param name="kinds">
    /// One entry per owner kind: the ids the caller supplied for it, and how a record matches those ids. The
    /// builder is only invoked for a kind that survives <see cref="NonEmpty"/>, so it never has to consider the
    /// empty case.
    /// </param>
    public static Expression<Func<T, bool>>? AnyNamedKind<T>(
        params (IEnumerable<Guid>? Ids, Func<List<Guid>, Expression<Func<T, bool>>> Match)[] kinds)
    {
        Expression<Func<T, bool>>? folded = null;

        foreach (var (ids, match) in kinds)
        {
            var named = NonEmpty(ids);
            if (named.Count == 0)
            {
                continue;
            }

            var predicate = match(named);
            folded = folded is null ? predicate : Or(folded, predicate);
        }

        return folded;
    }

    /// <summary>An empty id is not a reference: drop it rather than reject it. This is a filter, not a write —
    /// and the write paths already drop empty ids from a bare id list. Exposed so the specifications' other
    /// filters share one definition of "supplied" with the owner group rather than keeping a copy each.</summary>
    public static List<Guid> NonEmpty(IEnumerable<Guid>? ids) =>
        ids is null ? [] : ids.Where(id => id != Guid.Empty).Distinct().ToList();

    /// <summary>
    /// ORs two predicates that were each written with their own lambda parameter.
    /// <para>
    /// The rebinding is the whole job. <c>Expression.OrElse</c> over two bodies that still reference their
    /// original parameters produces a tree that compiles happily and cannot be translated — the provider meets a
    /// parameter the lambda does not declare. Both bodies are rewritten onto one parameter first, which is what
    /// makes the result an ordinary predicate a query provider can read.
    /// </para>
    /// </summary>
    private static Expression<Func<T, bool>> Or<T>(
        Expression<Func<T, bool>> left,
        Expression<Func<T, bool>> right)
    {
        var parameter = Expression.Parameter(typeof(T), "entity");

        return Expression.Lambda<Func<T, bool>>(
            Expression.OrElse(RebindTo(left, parameter), RebindTo(right, parameter)),
            parameter);
    }

    private static Expression RebindTo<T>(Expression<Func<T, bool>> predicate, ParameterExpression parameter) =>
        new ParameterRebinder(predicate.Parameters[0], parameter).Visit(predicate.Body);

    /// <summary>Replaces every reference to one lambda parameter with another, leaving the rest of the tree
    /// untouched.</summary>
    private sealed class ParameterRebinder(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        private readonly ParameterExpression _from = from;
        private readonly ParameterExpression _to = to;

        protected override Expression VisitParameter(ParameterExpression node) =>
            node == _from ? _to : base.VisitParameter(node);
    }
}
