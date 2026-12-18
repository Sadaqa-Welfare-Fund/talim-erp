using System.Linq.Expressions;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;
using Talim.Erp.Srm.Application.Common.Search.Filters;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Search;

/// <summary>
/// Compiles the validated filter tree (spec §4.2–4.3) into one predicate over <see cref="SearchDocument"/>:
/// <c>all</c> → <c>AndAlso</c>, <c>any</c> → <c>OrElse</c>, a group recurses once.
/// <para>
/// <strong>The complement rule.</strong> Every condition is compiled in its <em>positive</em> form — <c>in</c> for
/// <c>notIn</c>, <c>isNotEmpty</c> for <c>isEmpty</c>, <c>is true</c> for <c>is false</c> — guarded by the field's
/// applicability on <c>EntityType</c> (never on the column value). A negative condition is then exactly
/// <c>NOT</c> that: true on every row the field does not apply to, and on an applicable row the complement of the
/// positive form, so <c>notIn</c> keeps a null column. Each positive form is written so it is never SQL
/// <c>NULL</c> (explicit <c>IS NOT NULL</c> guards), which is what makes the <c>NOT</c> exact.
/// </para>
/// <para>
/// Arrays use Npgsql's <c>List&lt;Guid&gt;</c> translations (<c>&amp;&amp;</c> for any, <c>@&gt;</c> for all), served
/// by the GIN indexes. Ancestry fields compile to <c>Contains</c> over subqueries on the live <c>Projects</c>,
/// <c>Contacts</c> and <c>Tasks</c> tables (<c>IN (SELECT …)</c>), so a re-parent is visible at once with no
/// re-projection. Every operand is a captured variable, so it reaches SQL as a parameter. Every predicate is
/// rebound onto one shared lambda parameter (the <see cref="OwnerFilter"/> rebinder approach).
/// </para>
/// </summary>
internal static class SearchFilterCompiler
{
    private delegate Expression<Func<SearchDocument, bool>> FieldCompiler(
        SearchFieldCondition condition, SearchOperator positive, Context context);

    private sealed record Context(SrmDbContext Db, Guid? LocalUserId, DateTimeOffset NowUtc);

    /// <summary>One compiler per field. Each returns the column predicate for the <em>positive</em> operator it is
    /// handed; applicability and negation are applied once, around it.</summary>
    private static readonly IReadOnlyDictionary<SearchField, FieldCompiler> Compilers =
        new Dictionary<SearchField, FieldCompiler>
        {
            [SearchField.Status] = StatusPredicate,
            [SearchField.Priority] = (c, _, _) => PriorityPredicate(c),
            [SearchField.Tag] = (c, op, _) => op == SearchOperator.All ? ContainsAll(Ids(c)) : TagsOverlap(Ids(c)),
            [SearchField.Country] = (c, _, _) => CountriesOverlap(Ids(c)),
            [SearchField.Responsible] = ResponsiblePredicate,
            [SearchField.Partner] = (c, _, ctx) => UnderPartner(Ids(c), ctx.Db),
            [SearchField.Campaign] = (c, _, ctx) => UnderCampaign(Ids(c), ctx.Db),
            [SearchField.Project] = (c, _, ctx) => UnderProject(Ids(c), ctx.Db),
            [SearchField.Paused] = (_, _, _) => d => d.IsPaused == true,
            [SearchField.Blocked] = (_, _, _) => d => d.IsBlocked == true,
            [SearchField.Overdue] = (_, _, ctx) => OverduePredicate(ctx.NowUtc),
            [SearchField.Due] = (c, op, _) => DuePredicate(Window(c, op)),
            [SearchField.RecordType] = (c, _, _) => RecordTypePredicate(Ids(c)),
            [SearchField.Updated] = (c, op, _) => UpdatedPredicate(Window(c, op)),
            [SearchField.Created] = (c, op, _) => CreatedPredicate(Window(c, op)),
        };

    /// <summary>The fields that have a compiler — every <see cref="SearchField"/> member (a unit test holds it).
    /// </summary>
    internal static IReadOnlyCollection<SearchField> CompiledFields => [.. Compilers.Keys];

    public static Expression<Func<SearchDocument, bool>> Compile(
        SearchFilter filter, SrmDbContext db, Guid? localUserId, DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(db);

        var parameter = Expression.Parameter(typeof(SearchDocument), "d");
        var body = CompileFilter(filter, new Context(db, localUserId, nowUtc), parameter, allowGroups: true);
        return Expression.Lambda<Func<SearchDocument, bool>>(body, parameter);
    }

    private static Expression CompileFilter(
        SearchFilter filter, Context context, ParameterExpression parameter, bool allowGroups)
    {
        Expression? body = null;
        foreach (var condition in filter.Conditions)
        {
            var next = condition switch
            {
                SearchFieldCondition field => Rebind(CompileCondition(field, context), parameter),
                SearchGroupCondition group when allowGroups =>
                    CompileFilter(group.Group, context, parameter, allowGroups: false),
                SearchGroupCondition => throw new InvalidOperationException(
                    "A filter group cannot hold a group; the parser refuses that shape."),
                _ => throw new InvalidOperationException($"Unknown filter condition {condition.GetType().Name}."),
            };

            body = body is null
                ? next
                : filter.Match == SearchMatch.All ? Expression.AndAlso(body, next) : Expression.OrElse(body, next);
        }

        return body ?? throw new InvalidOperationException("A filter holds at least one condition.");
    }

    /// <summary>Applicability AND the positive column predicate; NOT of that for a negative condition.</summary>
    private static Expression<Func<SearchDocument, bool>> CompileCondition(SearchFieldCondition condition, Context context)
    {
        if (!Compilers.TryGetValue(condition.Field, out var compiler))
        {
            throw new InvalidOperationException($"No compiler for search field '{condition.Field.Name}'.");
        }

        var positive = compiler(condition, PositiveOf(condition.Operator), context);
        var applicable = Applicability(condition.Field);
        if (applicable is not null)
        {
            positive = And(applicable, positive);
        }

        return condition.IsNegative ? Not(positive) : positive;
    }

    private static SearchOperator PositiveOf(SearchOperator op) => op switch
    {
        SearchOperator.NotIn => SearchOperator.In,
        SearchOperator.IsEmpty => SearchOperator.IsNotEmpty,
        _ => op, // `is false` compiles as `is true` and is negated by IsNegative.
    };

    /// <summary><c>EntityType ∈ applies(field)</c>, or null when the field applies to every type.</summary>
    private static Expression<Func<SearchDocument, bool>>? Applicability(SearchField field)
    {
        if (SrmModule.List.All(field.AppliesTo))
        {
            return null;
        }

        var types = field.ApplicableTypes.Select(t => t.Name).ToArray();
        return d => types.Contains(d.EntityType);
    }

    // ── Values ──

    private static List<Guid> Ids(SearchFieldCondition condition) =>
        condition.Values.OfType<SearchIdValue>().Select(v => v.Id).Distinct().ToList();

    private static Expression<Func<SearchDocument, bool>> False() => d => false;

    // ── Field predicates (positive forms, never SQL NULL) ──

    /// <summary>Unqualified names are a union over every type that has them; a qualified value narrows to its type.
    /// </summary>
    private static Expression<Func<SearchDocument, bool>> StatusPredicate(
        SearchFieldCondition condition, SearchOperator positive, Context context)
    {
        var statuses = condition.Values.OfType<SearchStatusValue>().Distinct().ToList();
        var names = statuses.Where(s => s.Type is null).Select(s => s.Name).ToList();

        Expression<Func<SearchDocument, bool>>? predicate = names.Count == 0
            ? null
            : d => d.Status != null && names.Contains(d.Status);

        foreach (var qualified in statuses.Where(s => s.Type is not null))
        {
            var type = qualified.Type!.Name;
            var name = qualified.Name;
            Expression<Func<SearchDocument, bool>> pair = d => d.EntityType == type && d.Status == name;
            predicate = predicate is null ? pair : Or(predicate, pair);
        }

        return predicate ?? False();
    }

    private static Expression<Func<SearchDocument, bool>> PriorityPredicate(SearchFieldCondition condition)
    {
        var names = condition.Values.OfType<SearchPriorityValue>().Select(v => v.Name).Distinct().ToList();
        return d => d.Priority != null && names.Contains(d.Priority);
    }

    private static Expression<Func<SearchDocument, bool>> TagsOverlap(List<Guid> ids) =>
        ids.Count == 0 ? False() : d => d.TagIds.Any(t => ids.Contains(t));

    /// <summary>Npgsql emits <c>@ids &lt;@ "TagIds"</c>: <c>"TagIds" @&gt; @ids</c> commuted, one GIN probe.</summary>
    private static Expression<Func<SearchDocument, bool>> ContainsAll(List<Guid> ids) =>
        ids.Count == 0 ? False() : d => ids.All(i => d.TagIds.Contains(i));

    private static Expression<Func<SearchDocument, bool>> CountriesOverlap(List<Guid> ids) =>
        ids.Count == 0 ? False() : d => d.CountryIds.Any(c => ids.Contains(c));

    /// <summary><c>me</c> becomes the local user; without one it is removed, so an emptied list is false (and its
    /// <c>notIn</c> true).</summary>
    private static Expression<Func<SearchDocument, bool>> ResponsiblePredicate(
        SearchFieldCondition condition, SearchOperator positive, Context context)
    {
        if (positive == SearchOperator.IsNotEmpty)
        {
            return d => d.ResponsibleUserId != null;
        }

        var ids = Ids(condition);
        if (context.LocalUserId is { } me && condition.Values.OfType<SearchMeValue>().Any() && !ids.Contains(me))
        {
            ids.Add(me);
        }

        return ids.Count == 0
            ? False()
            : d => d.ResponsibleUserId != null && ids.Contains(d.ResponsibleUserId.Value);
    }

    private static Expression<Func<SearchDocument, bool>> RecordTypePredicate(List<Guid> ids) =>
        ids.Count == 0 ? False() : d => d.TypeId != null && ids.Contains(d.TypeId.Value);

    /// <summary>
    /// The tasks list's overdue rule (<c>TaskItem.OverdueAsOf</c>): due before now and not <c>Completed</c> or
    /// <c>Cancelled</c>; blocked is deliberately not an exclusion. Restated over the projection's columns because
    /// the aggregate's expression is typed on <c>TaskItem</c>.
    /// </summary>
    private static Expression<Func<SearchDocument, bool>> OverduePredicate(DateTimeOffset nowUtc)
    {
        var completed = TaskItemStatus.Completed.Name;
        var cancelled = TaskItemStatus.Cancelled.Name;
        return d => d.DueAt != null && d.DueAt < nowUtc
            && d.Status != null && d.Status != completed && d.Status != cancelled;
    }

    // ── Ancestry (spec §4.2, D1: query-time expansion over the live source) ──
    //
    // Deliberate: these run against the source tables whatever the caller may read of the parent type. A caller
    // without srm:partners.read can still filter by a partner id it already holds. Only ids flow in, no parent
    // name or row is ever emitted, the rows returned stay limited to the caller's readable types (Matching
    // restricts first), and an unknown id simply matches nothing (§4.2 "no existence check"). What can be learnt
    // is "this readable row sits under X", never X's existence or content. Do not "fix" this by gating on the
    // parent's read permission without a spec change.

    /// <summary><c>PartnerId ∈ X</c>, or <c>ProjectId ∈ P(X)</c>, or <c>ContactId ∈ C(X)</c>, or <c>TaskId</c> of a
    /// task under any of those.</summary>
    private static Expression<Func<SearchDocument, bool>> UnderPartner(List<Guid> ids, SrmDbContext db)
    {
        if (ids.Count == 0)
        {
            return False();
        }

        var projects = db.Projects.Where(p => ids.Contains(p.PartnerId)).Select(p => (Guid?)p.Id);
        var contacts = db.Contacts
            .Where(c => c.PartnerId != null && ids.Contains(c.PartnerId.Value))
            .Select(c => (Guid?)c.Id);
        var tasks = db.Tasks
            .Where(t => (t.PartnerId != null && ids.Contains(t.PartnerId.Value))
                || (t.ProjectId != null && projects.Contains(t.ProjectId))
                || (t.ContactId != null && contacts.Contains(t.ContactId)))
            .Select(t => (Guid?)t.Id);

        return d => (d.PartnerId != null && ids.Contains(d.PartnerId.Value))
            || (d.ProjectId != null && projects.Contains(d.ProjectId))
            || (d.ContactId != null && contacts.Contains(d.ContactId))
            || (d.TaskId != null && tasks.Contains(d.TaskId));
    }

    /// <summary><c>CampaignId ∈ X</c>, or <c>ProjectId</c> of a project of X, or <c>TaskId</c> of a task on X or on
    /// such a project.</summary>
    private static Expression<Func<SearchDocument, bool>> UnderCampaign(List<Guid> ids, SrmDbContext db)
    {
        if (ids.Count == 0)
        {
            return False();
        }

        var projects = db.Projects.Where(p => ids.Contains(p.CampaignId)).Select(p => (Guid?)p.Id);
        var tasks = db.Tasks
            .Where(t => (t.CampaignId != null && ids.Contains(t.CampaignId.Value))
                || (t.ProjectId != null && projects.Contains(t.ProjectId)))
            .Select(t => (Guid?)t.Id);

        return d => (d.CampaignId != null && ids.Contains(d.CampaignId.Value))
            || (d.ProjectId != null && projects.Contains(d.ProjectId))
            || (d.TaskId != null && tasks.Contains(d.TaskId));
    }

    /// <summary><c>ProjectId ∈ X</c>, or <c>TaskId</c> of a task on X.</summary>
    private static Expression<Func<SearchDocument, bool>> UnderProject(List<Guid> ids, SrmDbContext db)
    {
        if (ids.Count == 0)
        {
            return False();
        }

        var tasks = db.Tasks
            .Where(t => t.ProjectId != null && ids.Contains(t.ProjectId.Value))
            .Select(t => (Guid?)t.Id);

        return d => (d.ProjectId != null && ids.Contains(d.ProjectId.Value))
            || (d.TaskId != null && tasks.Contains(d.TaskId));
    }

    // ── Dates (DayWindow, UTC days) ──

    /// <summary><c>before d</c> = <c>[−∞, start(d))</c>; <c>after d</c> = <c>[endExclusive(d), ∞)</c>;
    /// <c>between a b</c> = <c>[start(a), endExclusive(b))</c>. So before/after exclude the day, between includes
    /// both.</summary>
    private static (DateTimeOffset? From, DateTimeOffset? To) Window(SearchFieldCondition condition, SearchOperator op)
    {
        var days = condition.Values.OfType<SearchDateValue>().Select(v => v.Date).ToList();
        return op switch
        {
            SearchOperator.Before => (null, DayWindow.StartOfDayUtc(days[0])),
            SearchOperator.After => (DayWindow.EndOfDayExclusiveUtc(days[0]), null),
            SearchOperator.Between => (DayWindow.StartOfDayUtc(days[0]), DayWindow.EndOfDayExclusiveUtc(days[1])),
            _ => throw new InvalidOperationException($"'{op}' is not a date operator."),
        };
    }

    private static Expression<Func<SearchDocument, bool>> DuePredicate((DateTimeOffset? From, DateTimeOffset? To) w)
    {
        Expression<Func<SearchDocument, bool>> predicate = d => d.DueAt != null;
        if (w.From is { } from)
        {
            predicate = And(predicate, d => d.DueAt >= from);
        }

        if (w.To is { } to)
        {
            predicate = And(predicate, d => d.DueAt < to);
        }

        return predicate;
    }

    private static Expression<Func<SearchDocument, bool>> UpdatedPredicate((DateTimeOffset? From, DateTimeOffset? To) w)
    {
        Expression<Func<SearchDocument, bool>> predicate = d => true;
        if (w.From is { } from)
        {
            predicate = And(predicate, d => d.UpdatedOnUtc >= from);
        }

        if (w.To is { } to)
        {
            predicate = And(predicate, d => d.UpdatedOnUtc < to);
        }

        return predicate;
    }

    private static Expression<Func<SearchDocument, bool>> CreatedPredicate((DateTimeOffset? From, DateTimeOffset? To) w)
    {
        Expression<Func<SearchDocument, bool>> predicate = d => true;
        if (w.From is { } from)
        {
            predicate = And(predicate, d => d.CreatedOnUtc >= from);
        }

        if (w.To is { } to)
        {
            predicate = And(predicate, d => d.CreatedOnUtc < to);
        }

        return predicate;
    }

    // ── Composition on one parameter ──

    private static Expression<Func<SearchDocument, bool>> And(
        Expression<Func<SearchDocument, bool>> left, Expression<Func<SearchDocument, bool>> right) =>
        Combine(left, right, Expression.AndAlso);

    private static Expression<Func<SearchDocument, bool>> Or(
        Expression<Func<SearchDocument, bool>> left, Expression<Func<SearchDocument, bool>> right) =>
        Combine(left, right, Expression.OrElse);

    private static Expression<Func<SearchDocument, bool>> Not(Expression<Func<SearchDocument, bool>> predicate) =>
        Expression.Lambda<Func<SearchDocument, bool>>(Expression.Not(predicate.Body), predicate.Parameters);

    private static Expression<Func<SearchDocument, bool>> Combine(
        Expression<Func<SearchDocument, bool>> left,
        Expression<Func<SearchDocument, bool>> right,
        Func<Expression, Expression, BinaryExpression> combine)
    {
        var parameter = left.Parameters[0];
        return Expression.Lambda<Func<SearchDocument, bool>>(
            combine(left.Body, Rebind(right, parameter)), parameter);
    }

    private static Expression Rebind(LambdaExpression lambda, ParameterExpression parameter) =>
        new ParameterRebinder(lambda.Parameters[0], parameter).Visit(lambda.Body);

    /// <summary>Replaces every reference to one lambda parameter with another (the <see cref="OwnerFilter"/>
    /// approach; no LinqKit).</summary>
    private sealed class ParameterRebinder(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            node == from ? to : base.VisitParameter(node);
    }
}
