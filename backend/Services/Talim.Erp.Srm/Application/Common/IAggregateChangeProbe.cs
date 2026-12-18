namespace Talim.Erp.Srm.Application.Common;

/// <summary>
/// Reports which properties of a tracked aggregate are currently dirty, as names.
/// <para>
/// <strong>Names, never values.</strong> The result carries property names alone, and neither the loaded value
/// nor the pending one is obtainable through it. That is not a convenience — it is the property that keeps
/// account numbers, IBANs, e-mail addresses and phone numbers out of the activity log by construction rather
/// than by a filter somebody has to maintain. A future overload returning values would remove that guarantee
/// for every caller at once, which is why there is not one.
/// </para>
/// <para>
/// <strong>Call it after the setters and before the write is staged.</strong> The aggregate is tracked from the
/// moment it was loaded, so asking earlier reports nothing and asking after the repository call still works —
/// but the position is the contract, not an accident of when change detection happens to run. Callers that
/// drift out of that order keep working by luck and set the example for the next one.
/// </para>
/// <para>
/// <strong>It sees the aggregate's own entry, and only that.</strong> Multi-column owned types (an
/// <c>OwnsOne</c> address, a period) and child collections get change-tracker entries of their own and do not
/// appear here. The line runs between one column and several rather than between primitives and value objects:
/// a value object mapped through a converter to a single column — an e-mail, a phone, a SmartEnum — is an
/// ordinary scalar of the root and <em>is</em> reported, by name.
/// <para>
/// One exception, deliberate and narrow: <strong>tag links</strong>. A collection of <c>TagLink</c> rows that
/// gained or lost a row is reported by its navigation name (<c>Tags</c>), so a tag-only edit names what moved.
/// Every other child collection stays unseen.
/// </para>
/// <para>
/// A caller therefore may <em>not</em> read an empty result as "nothing changed": it means "nothing was
/// detected", and the two are different claims. The aggregates that consume this treat the distinction
/// explicitly — see <c>UpdatedFields</c>.
/// </para>
/// </para>
/// <para>Asking costs no database round trip: the answer is already in the unit of work.</para>
/// </summary>
public interface IAggregateChangeProbe
{
    /// <summary>The names of the aggregate's own modified properties, in no guaranteed order. Empty when
    /// nothing was detected — which is not the same as nothing having changed. See the type remarks.</summary>
    IReadOnlyCollection<string> ModifiedPropertyNames<TAggregate>(TAggregate aggregate)
        where TAggregate : class;
}
