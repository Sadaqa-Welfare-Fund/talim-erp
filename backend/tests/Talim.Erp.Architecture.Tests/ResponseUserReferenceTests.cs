using System.Reflection;
using Talim.Erp.ApiContracts.Srm.Responses;

namespace Talim.Erp.Architecture.Tests;

/// <summary>
/// Fitness function for `srm-user-references`: no SRM response carries a bare user id.
///
/// The capability has stated this since it was written, `docs/API.md` repeats it with the reasoning, and every
/// response in the module complied — and then one shipped that did not. What separated the rules that could
/// not be broken from the one that was is only this: the others had a test.
/// <code>
/// paged specification ends its ordering on Id       PagedQueryOrderingTests          failed the build
/// paged query validates its bounds                  PagedQueryBoundsTests            failed the build
/// id-addressed catalogue endpoint maps NotFound     CatalogueEndpointResultMapping   failed the build
/// no bare *UserId in a response                     (nothing)                        shipped broken
/// </code>
///
/// <para>
/// <strong>Scope, stated so a green build is not read as more than it is.</strong> This checks user ids and
/// nothing else. It proves nothing about other bare reference ids — `PartnerAssessmentRatingResponse.PartnerId`
/// and `AssessmentCriterionResponse.PartnerTypeId` are both deliberately bare, and both are outside what this
/// asserts. Widening the rule to every reference id is worth doing and needs a justified allow-list per entry,
/// which is its own change rather than a footnote to this one.
/// </para>
/// </summary>
public class ResponseUserReferenceTests
{
    /// <summary>
    /// Deliberate exceptions, keyed `TypeName.PropertyName`, each carrying its reason.
    ///
    /// It is <b>empty</b>, and that is the point: nothing in the module needs allowing, so the first entry
    /// anyone adds stands out in a diff and has to arrive with a justification. An entry without a reason is a
    /// suppressed failure wearing the clothes of a decision.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> Allowed =
        new Dictionary<string, string>();

    /// <summary>Guards against a discovery change that silently matches nothing: an empty set would make the
    /// assertion below vacuously true, which is the failure mode `PagedQueryBoundsTests` and
    /// `PagedQueryOrderingTests` each keep a count for.</summary>
    private const int MinimumExpectedResponseTypes = 20;

    private static List<Type> DiscoverResponseTypes() =>
        typeof(PartnerResponse).Assembly
            .GetTypes()
            .Where(t => t.IsClass
                        && !t.IsAbstract
                        && t.Namespace is not null
                        && t.Namespace.StartsWith("Talim.Erp.ApiContracts.Srm.Responses", StringComparison.Ordinal))
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .ToList();

    [Fact]
    public void Discovery_finds_the_response_records()
    {
        var discovered = DiscoverResponseTypes();

        Assert.True(
            discovered.Count >= MinimumExpectedResponseTypes,
            $"Discovery found {discovered.Count} response types, fewer than the {MinimumExpectedResponseTypes} " +
            "expected. Either the namespace moved or the filter stopped matching — either way every assertion " +
            "in this file would pass without checking anything.");
    }

    [Fact]
    public void No_response_carries_a_bare_user_id()
    {
        var offenders = DiscoverResponseTypes()
            .SelectMany(type => type
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.Name.EndsWith("UserId", StringComparison.Ordinal))
                .Select(p => $"{type.Name}.{p.Name}"))
            .Where(key => !Allowed.ContainsKey(key))
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToList();

        Assert.True(
            offenders.Count == 0,
            "A response carries a bare user id. `srm-user-references` requires every user reference to be " +
            "`{ id, name }` — carry it as UserRefResponse and resolve the name for the whole page, the way " +
            "NoteResponse.Author does. Offending properties:\n  " + string.Join("\n  ", offenders));
    }
}
