namespace Talim.Erp.Srm.Domain.Common;

/// <summary>
/// The fields a full-replace edit is reported as having changed, once the ones that already announce
/// themselves have been taken out.
/// <para>
/// <strong>Why this is shared rather than repeated.</strong> Six aggregates record an edit, each with its own
/// list of fields that raise an event of their own, but all six obey one rule about what an empty list means —
/// and that rule is the part that is expensive to get wrong. The <em>list</em> belongs to each aggregate,
/// because only the aggregate knows which of its fields raise events; the <em>rule</em> lives here, so six
/// copies cannot drift into five interpretations. It sits under <c>Domain/Common</c> rather than in any one
/// aggregate's folder for the same reason, and it is a single shared concept rather than a bucket of types
/// grouped by technical kind.
/// </para>
/// <para>
/// <strong>The two empty lists.</strong> A detection list can end up empty for two unrelated reasons, and
/// collapsing them loses a record or duplicates one:
/// </para>
/// <list type="bullet">
///   <item>
///     <description>
///     <em>Nothing was detected at all.</em> The change was invisible to detection — an owned value object, a
///     child collection. The edit still happened, so it is reported with no field names. Suppressing it here
///     would silently drop every address-only or collection-only edit from the trail, which is worse than any
///     duplicate.
///     </description>
///   </item>
///   <item>
///     <description>
///     <em>Something was detected, and every one of it already has its own event.</em> Reassigning a manager,
///     relinking a contact, moving a due-diligence status — each already appends its own row. Reporting the
///     edit as well would put a redundant line beside every one of them.
///     </description>
///   </item>
/// </list>
/// </summary>
/// <param name="Names">The fields to name in the record. Empty means the edit is real but was not detected.</param>
public sealed record UpdatedFields(IReadOnlyList<string> Names)
{
    /// <summary>
    /// What to report for an edit, or <c>null</c> when the edit needs no record of its own because a more
    /// specific event has already made one. See the type remarks for why those are two different answers.
    /// </summary>
    /// <param name="detected">What the change probe saw. Empty means it saw nothing, not that nothing changed.</param>
    /// <param name="recordedByTheirOwnEvent">The aggregate's own fields that raise an event of their own.</param>
    public static UpdatedFields? Report(
        IReadOnlyCollection<string>? detected, IReadOnlySet<string> recordedByTheirOwnEvent)
    {
        var seen = detected ?? [];
        var names = seen.Where(name => !recordedByTheirOwnEvent.Contains(name)).ToList();

        return seen.Count > 0 && names.Count == 0 ? null : new UpdatedFields(names);
    }
}
