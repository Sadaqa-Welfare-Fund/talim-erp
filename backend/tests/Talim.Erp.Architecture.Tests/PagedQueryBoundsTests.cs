using System.Reflection;
using Ardalis.Result;
using FluentValidation;
using Mediator;
using Microsoft.Extensions.DependencyInjection;
using Talim.Erp.Notifications.Application.Features.Notifications.Queries.GetUserNotifications;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Features.Partners.Commands.CreatePartner;

namespace Talim.Erp.Architecture.Tests;

/// <summary>
/// Fitness function for `paged-query-bounds`: every paged read rejects paging input outside `1..100` and any
/// page combination whose offset would overflow int32.
///
/// This cannot be enforced at runtime. <c>ValidationBehavior</c> fails open — with no registered validator for
/// a request it forwards unchecked — which is exactly how five paged queries shipped with no bounds at all and
/// nothing failed at build, test or runtime. So the rule is enforced where a missing or wrong validator is
/// visible: here.
///
/// The test resolves validators from a container built the same way production builds it, rather than
/// reflecting over validator classes directly. A validator that exists but is never registered is the same
/// bug as one that does not exist, and only the container can tell the difference. Paged queries are
/// discovered by return type rather than by name: <c>PaginationResult&lt;T&gt;</c> exists for one purpose, so a
/// query that returns a page cannot avoid naming it, and a query that does not cannot accidentally match.
/// Discovery rather than a hand-maintained list is what makes the next paged read covered by default — a list
/// would need someone to remember, which is the thing that already failed.
/// </summary>
public class PagedQueryBoundsTests
{
    private const int MaxPageSize = 100;

    // Guards against a reflection change that silently matches nothing: an empty set would make every
    // assertion below vacuously true. Sixteen paged queries today:
    //   SRM (15)           the eight lists (campaigns, contacts, documents, notes, partners, partner
    //                      assessment ratings, projects, tasks), the five activity logs, the system-wide
    //                      interaction feed, and global search (its result carries the page alongside facets)
    //   Notifications (1)  the user's inbox
    //
    // The feed is the first paged read here that is not served by one ordered query: it merges the five
    // activity logs, so beyond the bounds every paged read honours it carries a second ceiling of its own on
    // how deep a caller may page. That extra rule is its validator's business, not this file's — what matters
    // here is that the feed is discovered and therefore held to the shared bounds like everything else.
    private const int ExpectedPagedQueryCount = 16;

    private static readonly Assembly SrmApplication = typeof(CreatePartnerCommand).Assembly;

    /// <summary>
    /// Added when the Notifications module gained its first paged read. This test scanned SRM alone until then,
    /// so the notification inbox would have been the first paged query in the repository that nothing checked —
    /// the same gap, in a second module, that the rule exists because of.
    /// </summary>
    private static readonly Assembly NotificationsApplication =
        typeof(GetUserNotificationsQuery).Assembly;

    private static readonly Assembly[] PagedQueryAssemblies = [SrmApplication, NotificationsApplication];

    private static readonly ServiceProvider Provider = BuildProvider();

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();

        // The same calls the modules make in their own registration extensions. Registering validators any
        // other way here would test a container production does not use.
        foreach (var assembly in PagedQueryAssemblies)
        {
            services.AddValidatorsFromAssembly(assembly);
        }

        return services.BuildServiceProvider();
    }

    public static TheoryData<Type> PagedQueryTypes()
    {
        var data = new TheoryData<Type>();
        foreach (var type in DiscoverPagedQueryTypes())
        {
            data.Add(type);
        }

        return data;
    }

    private static List<Type> DiscoverPagedQueryTypes() =>
        PagedQueryAssemblies
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .Where(type => type.GetInterfaces().Any(IsPagedRequest))
            .OrderBy(type => type.Name, StringComparer.Ordinal)
            .ToList();

    private static bool IsPagedRequest(Type @interface)
    {
        if (!@interface.IsGenericType || @interface.GetGenericTypeDefinition() != typeof(IRequest<>))
        {
            return false;
        }

        var response = @interface.GetGenericArguments()[0];
        if (!response.IsGenericType || response.GetGenericTypeDefinition() != typeof(Result<>))
        {
            return false;
        }

        return CarriesAPage(response.GetGenericArguments()[0]);
    }

    /// <summary>
    /// A query pages if its payload <em>is</em> a page or <em>carries</em> one.
    ///
    /// <para>
    /// The second case was added with the notification inbox, which returns the page wrapped alongside an
    /// unread count. Matching only the bare <c>PaginationResult&lt;T&gt;</c> would have let it through — and a
    /// query that pages inside an envelope needs its bounds validated exactly as much as one that does not.
    /// The shape of the response is not what the rule is about; paging is.
    /// </para>
    ///
    /// <para>
    /// One level deep, deliberately. A recursive walk would start matching types that merely happen to hold a
    /// page somewhere in their graph, and this check is meant to be obvious about what it covers.
    /// </para>
    /// </summary>
    private static bool CarriesAPage(Type payload)
    {
        if (IsPage(payload))
        {
            return true;
        }

        return payload
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Any(property => IsPage(property.PropertyType));
    }

    private static bool IsPage(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(PaginationResult<>);

    [Fact]
    public void Discovery_finds_every_paged_query()
    {
        var discovered = DiscoverPagedQueryTypes();

        Assert.Equal(ExpectedPagedQueryCount, discovered.Count);
    }

    [Theory]
    [MemberData(nameof(PagedQueryTypes))]
    public void Paged_query_has_a_registered_validator(Type queryType)
    {
        Assert.NotNull(ResolveValidator(queryType));
    }

    [Theory]
    [MemberData(nameof(PagedQueryTypes))]
    public void Paged_query_rejects_out_of_bounds_paging(Type queryType)
    {
        var validator = ResolveValidator(queryType);
        Assert.NotNull(validator);

        var rejected = new (int PageNumber, int PageSize, string Case)[]
        {
            (1, MaxPageSize + 1, "page size above the ceiling"),
            (1, 0, "zero page size"),
            (1, -1, "negative page size"),
            (0, 20, "page number below one"),
            (-1, 20, "negative page number"),
            // The offset is computed as (PageNumber - 1) * PageSize in int; this combination wraps it
            // negative, which the database provider rejects as a 500 rather than a 400.
            (int.MaxValue, MaxPageSize, "overflowing offset"),
        };

        var accepted = rejected
            .Where(c => IsValid(validator, queryType, c.PageNumber, c.PageSize))
            .Select(c => c.Case)
            .ToArray();

        Assert.True(
            accepted.Length == 0,
            $"{queryType.Name} accepts paging it must reject: {string.Join(", ", accepted)}.");
    }

    [Theory]
    [MemberData(nameof(PagedQueryTypes))]
    public void Paged_query_accepts_paging_inside_the_bounds(Type queryType)
    {
        var validator = ResolveValidator(queryType);
        Assert.NotNull(validator);

        // The defaults every paged query record declares, and a non-default combination at the ceiling.
        Assert.True(IsValid(validator, queryType, 1, 20), $"{queryType.Name} rejects its own defaults.");
        Assert.True(IsValid(validator, queryType, 2, MaxPageSize), $"{queryType.Name} rejects a valid page.");
    }

    private static IValidator? ResolveValidator(Type queryType) =>
        Provider.GetService(typeof(IValidator<>).MakeGenericType(queryType)) as IValidator;

    private static bool IsValid(IValidator validator, Type queryType, int pageNumber, int pageSize)
    {
        var query = CreateQuery(queryType, pageNumber, pageSize);

        return validator.Validate(new ValidationContext<object>(query)).IsValid;
    }

    /// <summary>
    /// Builds a query instance carrying the given paging, leaving every other parameter at its declared default
    /// (or the type's default where there is none). Paged queries differ in shape — some take a required id
    /// first — so the paging arguments are located by parameter name rather than by position.
    /// </summary>
    private static object CreateQuery(Type queryType, int pageNumber, int pageSize)
    {
        var constructor = queryType.GetConstructors()
            .OrderByDescending(c => c.GetParameters().Length)
            .First();

        var arguments = constructor.GetParameters()
            .Select(parameter => parameter.Name switch
            {
                nameof(pageNumber) or "PageNumber" => pageNumber,
                nameof(pageSize) or "PageSize" => pageSize,
                _ => parameter.HasDefaultValue
                    ? parameter.DefaultValue
                    : DefaultOf(parameter.ParameterType),
            })
            .ToArray();

        return constructor.Invoke(arguments);
    }

    private static object? DefaultOf(Type type) =>
        type.IsValueType ? Activator.CreateInstance(type) : null;
}
