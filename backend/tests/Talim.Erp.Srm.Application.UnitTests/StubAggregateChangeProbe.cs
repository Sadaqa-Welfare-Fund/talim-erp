using Talim.Erp.Srm.Application.Common;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// A change probe that reports whatever it was told to, for handler tests that have no change tracker.
/// <para>
/// The default — reporting nothing — is the honest one for a test with no EF context behind it: it is exactly
/// what the real probe answers for an aggregate it cannot see, and it drives the aggregates down their
/// "detection saw nothing" branch, so an edit is still recorded with a generic description. Tests that care
/// which fields are named say so explicitly.
/// </para>
/// </summary>
internal sealed class StubAggregateChangeProbe(params string[] modified) : IAggregateChangeProbe
{
    public IReadOnlyCollection<string> ModifiedPropertyNames<TAggregate>(TAggregate aggregate)
        where TAggregate : class => modified;
}
