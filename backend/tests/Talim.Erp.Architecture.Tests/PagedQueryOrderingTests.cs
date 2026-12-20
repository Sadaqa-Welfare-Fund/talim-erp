using System.Linq.Expressions;
using System.Reflection;
using Ardalis.Specification;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Srm.Domain.Common;
using Talim.Erp.Srm.Domain.Partners.Aggregates;

namespace Talim.Erp.Architecture.Tests;

/// <summary>
/// Fitness function for `paged-query-ordering`: every specification that returns a page orders by something
/// that cannot tie, which here means its ordering ends on <c>Id</c>.
///
/// This cannot be enforced at runtime, and that is the whole reason the test exists. A missing final key is not
/// a compile error, not an exception, and not a wrong-looking result: the page comes back the right size with
/// plausible rows. What actually happens is that rows sharing the ordering value have no defined relative
/// order, so the database may order them differently between two requests and offset paging returns one of them
/// on two pages while another appears on none. The missing row is indistinguishable from a row that does not
/// exist. Notes had the tiebreak from the start and said why; tasks, campaigns, contacts and partners did not,
/// and nothing surfaced it — the same shape as the five paged reads that shipped with no paging bounds at all
/// (see <see cref="PagedQueryBoundsTests"/>).
///
/// Specifications are discovered by whether they *page*, not by what they are called. Paging is what creates
/// the hazard: a specification that returns its whole result set has no page boundary for a tied row to fall
/// through, which is why the ten catalogue list specifications are outside this rule rather than exceptions to
/// it. Discovery rather than a hand-maintained list is what makes the next paged read covered by default.
/// </summary>
public class PagedQueryOrderingTests
{
    // Guards against a discovery change that silently matches nothing or stops matching a spec: an empty set
    // would make every assertion below vacuously true. Twenty paged reads today:
    //   SRM (18)            the eight lists (campaigns, contacts, documents, notes, partners, partner
    //                       assessment ratings, projects, tasks), the five per-aggregate activity logs, and the
    //                       five cross-parent activity feeds the system-wide interaction feed composes
    //   Notifications (2)   the user's inbox, and the dispatcher's due batch — which pages by Take without a
    //                       page number, and has carried the Id tiebreak since it was written
    //
    // Three earlier revisions of this number, kept because each records a decision rather than an edit:
    //
    //   14 → 13   the fourteenth was a unified ActivityByScopeSpecification described here as replacing the
    //             five per-aggregate logs. It never existed — the trail it belonged to was reverted and left
    //             its wiring behind, which `remove-unified-activity-log-wiring` cleared. Activity is
    //             partitioned per aggregate; consolidating it would have to be argued against
    //             `srm-activity-trail-scope`.
    //   13 → 15   this test scanned the SRM domain alone, so the Notifications module's paged specifications
    //             were invisible to it. Widening the scan found the dispatcher's existing due batch as well as
    //             the new inbox.
    //   15 → 20   the five cross-parent activity feeds were paged from the day they were written, but took an
    //             ActivityFeedFilter their chained constructor dereferences, so the neutral null threw and
    //             discovery read the throw as "does not page". This number and the discovery had both stopped
    //             being true, in the same direction, which is why nothing went red. `NeutralArgument` now
    //             supplies real neutral values and construction failures are loud — see `Pages`.
    private const int ExpectedPagedSpecificationCount = 20;

    // Ardalis.Specification 9.3.1 types Take/Skip as non-nullable int and uses -1 as the "never set" sentinel,
    // so "did this spec page?" is a comparison against that value, not a null check. Getting this wrong is not
    // subtle in one direction and invisible in the other: treating the sentinel as a real page made every
    // specification in the assembly look paged, including by-id reads. If the sentinel changes under a package
    // upgrade, the count guard above fails rather than the suite quietly checking the wrong set.
    private const int TakeNotSet = -1;

    private static readonly Assembly SrmDomain = typeof(Partner).Assembly;

    /// <summary>
    /// Added when the Notifications module gained its first paged read. This test scanned SRM alone until
    /// then, so a paged specification outside SRM could tie on its ordering and nothing would say so — which
    /// is the defect this whole file exists because of, in a module it could not see.
    /// </summary>
    private static readonly Assembly NotificationsDomain = typeof(Notification).Assembly;

    private static readonly Assembly[] PagedSpecificationAssemblies = [SrmDomain, NotificationsDomain];

    public static TheoryData<Type> PagedSpecificationTypes()
    {
        var data = new TheoryData<Type>();
        foreach (var type in DiscoverPagedSpecifications())
        {
            data.Add(type);
        }

        return data;
    }

    [Fact]
    public void Discovery_finds_every_paged_specification()
    {
        var discovered = DiscoverPagedSpecifications();

        Assert.Equal(ExpectedPagedSpecificationCount, discovered.Count);
    }

    [Theory]
    [MemberData(nameof(PagedSpecificationTypes))]
    public void Paged_specification_orders_by_something_that_cannot_tie(Type specificationType)
    {
        var spec = Instantiate(specificationType);

        var orderings = OrderExpressionsOf(spec);

        Assert.True(
            orderings.Count > 0,
            $"{specificationType.Name} pages but does not order. Offset paging over an unordered query has no " +
            "defined row order at all, so the pages it returns are arbitrary.");

        var finalKey = MemberNameOf(orderings[^1]);

        Assert.True(
            finalKey == nameof(IEntityStub.Id),
            $"{specificationType.Name} pages but its ordering ends on '{finalKey}' rather than 'Id'. Rows " +
            "sharing that value have no defined relative order, so one can be returned on two pages and " +
            "another on none. Add .ThenBy(x => x.Id) — see `paged-query-ordering`.");
    }

    private static List<Type> DiscoverPagedSpecifications() =>
        PagedSpecificationAssemblies
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .Where(IsSpecification)
            .Where(Pages)
            .OrderBy(type => type.Name, StringComparer.Ordinal)
            .ToList();

    private static bool IsSpecification(Type type) =>
        type.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ISpecification<>));

    /// <summary>
    /// Whether the specification, once built, carries a page window. Read off the built instance rather than
    /// guessed from the name, so a paged read called something else is still covered.
    /// <para>
    /// <strong>A specification that cannot be built fails here rather than being skipped.</strong> This used to
    /// swallow the construction failure and answer "does not page", which is the same answer a by-id read gives
    /// — so five paged cross-parent activity reads vanished from discovery and the count guard stayed green
    /// against a number that had also stopped being true. Every specification in both assemblies builds under
    /// the neutral arguments above, so a failure now means a constructor shape those arguments do not cover:
    /// worth extending <see cref="NeutralArgument"/> for, never worth silently exempting.
    /// </para>
    /// </summary>
    private static bool Pages(Type type) => TakeOf(Instantiate(type)) != TakeNotSet;

    /// <summary>
    /// Builds the specification through its constructor with neutral arguments — nulls for every optional
    /// filter, <c>1</c> for the paging, <c>default</c> for the rest — so no filter is applied and only the
    /// ordering and the page window are exercised.
    /// </summary>
    private static object Instantiate(Type type)
    {
        var constructor = type.GetConstructors()
            .OrderByDescending(c => c.GetParameters().Length)
            .FirstOrDefault()
            ?? throw new InvalidOperationException(
                $"{type.Name} is a specification with no public constructor, so nothing here can inspect it.");

        var arguments = constructor.GetParameters().Select(NeutralArgument).ToArray();

        try
        {
            return constructor.Invoke(arguments);
        }
        catch (TargetInvocationException ex)
        {
            // Named rather than swallowed. The failure this replaces returned null, which the discovery read as
            // "does not page" — the one answer that makes a paged specification disappear without a trace.
            throw new InvalidOperationException(
                $"Could not construct {type.Name} with neutral arguments "
                + $"({ex.InnerException?.GetType().Name}: {ex.InnerException?.Message}). Its constructor takes "
                + "something NeutralArgument has no neutral value for — extend that method rather than exempting "
                + "the specification, because a paged read that cannot be inspected here is a paged read whose "
                + "ordering nothing checks.",
                ex.InnerException);
        }
    }

    /// <summary>
    /// A value that narrows nothing, for one constructor parameter.
    /// <para>
    /// <strong>Null is not universally neutral, and assuming it was is what let five paged specifications
    /// disappear.</strong> A constructor that dereferences a reference-typed argument throws on null, and the
    /// discovery below used to read that throw as "this does not page". The two cases that bite are a filter
    /// object the constructor immediately calls into, and a sequence it enumerates; both have a real neutral
    /// value, so both get one here rather than a null that only looks neutral.
    /// </para>
    /// </summary>
    private static object? NeutralArgument(ParameterInfo parameter)
    {
        var type = parameter.ParameterType;

        // Paging: 1/1 rather than 0, which some specifications reject and which would make Skip negative.
        if (type == typeof(int) && parameter.Name is "pageNumber" or "pageSize")
        {
            return 1;
        }

        // The cross-parent activity reads take this and apply it in a chained constructor, so null throws
        // before the specification exists. `None` is the filter's own name for "narrows nothing".
        if (type == typeof(ActivityFeedFilter))
        {
            return ActivityFeedFilter.None;
        }

        // An empty sequence narrows nothing either, and is what the by-ids and by-names reads enumerate.
        // `string` is excluded because it is an IEnumerable<char> that no constructor means as a sequence.
        if (type != typeof(string) && SequenceElementOf(type) is { } element)
        {
            return Array.CreateInstance(element, 0);
        }

        return type.IsValueType && Nullable.GetUnderlyingType(type) is null
            ? Activator.CreateInstance(type)
            : null;
    }

    /// <summary>The element type of an array or generic sequence parameter, or null when it is neither.</summary>
    private static Type? SequenceElementOf(Type type) =>
        type.IsArray
            ? type.GetElementType()
            : type.IsGenericType && typeof(System.Collections.IEnumerable).IsAssignableFrom(type)
                ? type.GetGenericArguments().FirstOrDefault()
                : null;

    private static IReadOnlyList<object> OrderExpressionsOf(object spec)
    {
        var orderings = spec.GetType()
            .GetInterfaces()
            .Select(i => i.GetProperty(nameof(ISpecification<object>.OrderExpressions)))
            .FirstOrDefault(p => p is not null)
            ?.GetValue(spec);

        return orderings is null ? [] : ((System.Collections.IEnumerable)orderings).Cast<object>().ToList();
    }

    private static int TakeOf(object spec) =>
        (int?)spec.GetType()
            .GetInterfaces()
            .Select(i => i.GetProperty(nameof(ISpecification<object>.Take)))
            .FirstOrDefault(p => p is not null)
            ?.GetValue(spec)
        ?? TakeNotSet;

    /// <summary>
    /// The member an ordering selects. Unwraps the conversion the compiler inserts when the key type is not
    /// <c>object</c>, so a <c>Guid</c> key reads as <c>Id</c> rather than as a Convert node.
    /// </summary>
    private static string MemberNameOf(object orderExpressionInfo)
    {
        var keySelector = orderExpressionInfo.GetType()
            .GetProperty("KeySelector")!
            .GetValue(orderExpressionInfo) as LambdaExpression
            ?? throw new InvalidOperationException("An ordering carried no key selector.");

        var body = keySelector.Body;
        while (body is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unary)
        {
            body = unary.Operand;
        }

        return body is MemberExpression member
            ? member.Member.Name
            : body.ToString();
    }

    /// <summary>Names the <c>Id</c> member without depending on any one aggregate.</summary>
    private interface IEntityStub
    {
        Guid Id { get; }
    }
}
