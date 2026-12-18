using System.Reflection;
using Talim.Erp.ApiContracts.Srm.Responses;

namespace Talim.Erp.Architecture.Tests;

/// <summary>
/// Fitness function for `srm-user-references`: an activity row names its actor.
///
/// <para>
/// This is the complement of <see cref="ResponseUserReferenceTests"/>, and it exists because that test cannot
/// see this defect. It matches properties whose name ends in <c>UserId</c>, which is how the rule was phrased,
/// how `docs/API.md` repeated it, and how the one violation it caught was named. The five activity responses
/// carried their actor as <c>CreatedBy</c> — an audit stamp doing an actor's job — so every one of them
/// returned a bare user id while the check that exists to forbid exactly that stayed green:
/// </para>
/// <code>
/// PartnerAssessmentRatingResponse.RatedByUserId    ends with "UserId"   →  caught
/// PartnerActivityLogResponse.CreatedBy             does not             →  shipped
/// </code>
/// <para>
/// So this one checks the shape instead of the name: a response whose whole subject is an act must carry a
/// user reference. That rule cannot be expressed against types in general — a response's subject is not
/// something reflection can read — so it is aimed at the one family where it is unambiguous and where the
/// regression will actually happen: the sixth activity log, added by copying one of the five.
/// </para>
/// <para>
/// Deliberately narrow, and narrow in a way worth stating: a green result here says the five activity
/// responses declare an actor. It says nothing about the other twenty-odd responses carrying a
/// <c>CreatedBy</c>, and it should not — those record provenance and refer to no acting user, which is the
/// distinction `srm-user-references` now writes down. Widening this to "every response whose subject is an
/// act" needs a way to tell which those are, and that is its own change.
/// </para>
/// </summary>
public class ActivityResponseActorTests
{
    /// <summary>Guards against a discovery change that silently matches nothing: an empty set would make the
    /// assertion below vacuously true, the failure mode <see cref="PagedQueryOrderingTests"/> and
    /// <see cref="StatisticsEndpointConventionTests"/> each keep a count for. Five activity logs today —
    /// partner, campaign, project, contact, task — per `srm-activity-trail-scope`, which also says a sixth
    /// arrives as its own response rather than as a discriminator on one of these.</summary>
    private const int MinimumExpectedActivityResponseTypes = 5;

    private static List<Type> DiscoverActivityResponseTypes() =>
        typeof(PartnerResponse).Assembly
            .GetTypes()
            .Where(t => t.IsClass
                        && !t.IsAbstract
                        && t.Namespace is not null
                        && t.Namespace.StartsWith("Talim.Erp.ApiContracts.Srm.Responses", StringComparison.Ordinal)
                        && t.Name.EndsWith("ActivityLogResponse", StringComparison.Ordinal))
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .ToList();

    [Fact]
    public void Discovery_finds_the_activity_response_records()
    {
        var discovered = DiscoverActivityResponseTypes();

        Assert.True(
            discovered.Count >= MinimumExpectedActivityResponseTypes,
            $"Discovery found {discovered.Count} activity response types, fewer than the "
            + $"{MinimumExpectedActivityResponseTypes} expected. Either the naming convention moved or the "
            + "filter stopped matching — either way the assertion below would pass without checking anything.");
    }

    [Fact]
    public void Every_activity_response_names_its_actor()
    {
        var offenders = DiscoverActivityResponseTypes()
            .Where(type => !type
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Any(p => p.PropertyType == typeof(UserRefResponse)))
            .Select(type => type.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        Assert.True(
            offenders.Count == 0,
            "An activity response does not name its actor. An activity log exists to say who did what, so "
            + "`srm-user-references` requires the actor as `{ id, name }` — carry it as UserRefResponse and "
            + "resolve it from the row's audit stamp for the whole page in one lookup, the way the five "
            + "existing activity responses do. Leaving `CreatedBy` to serve as the actor is what this check "
            + "exists to catch: the stamp stays, raw, and the actor is a field of its own beside it. "
            + "Offending types:\n  " + string.Join("\n  ", offenders));
    }
}
