using System.Text;

namespace Talim.Erp.Srm.Application.Common;

/// <summary>
/// Composes the description an edit leaves on an activity log: a stem, and the fields that moved.
/// <para>
/// Shared by the five aggregates' update handlers rather than repeated in each. It takes primitives — a stem
/// and a list of names — and knows nothing about any slice's types, which is the same shape
/// <c>ActivityActorNameResolver</c> beside it takes and what keeps it out of any one feature folder.
/// </para>
/// <para>
/// <strong>Names only.</strong> Nothing here accepts a value, so no composition can put one in the log. That is
/// the property the whole edit-logging design rests on; an overload taking values would remove it for every
/// caller at once.
/// </para>
/// </summary>
public static class UpdateActivityDescription
{
    /// <summary>
    /// How many field names a description spells out before it summarises the rest.
    /// <para>
    /// Not a style preference: the activity logs truncate their description to a bounded maximum, and truncation
    /// cuts the end — so an unbounded list would be cut mid-word and lose the fact that it had been cut. Five
    /// names plus a count is always shorter than the bound, whatever the edit touched.
    /// </para>
    /// </summary>
    public const int MaxNamedFields = 5;

    /// <summary>
    /// The description for an edit. With no field names it reads as the bare stem — which is what an edit
    /// detection could not see looks like, and it is deliberately not distinguishable from any other undetected
    /// edit, because the log has nothing further to say about it.
    /// </summary>
    /// <param name="stem">The sentence without its field list, e.g. "Partner profile updated".</param>
    /// <param name="changedFields">Property identifiers, in the order they should be read.</param>
    public static string Compose(string stem, IReadOnlyList<string>? changedFields)
    {
        if (changedFields is not { Count: > 0 })
        {
            return $"{stem}.";
        }

        var named = changedFields.Take(MaxNamedFields).Select(Humanize);
        var remaining = changedFields.Count - MaxNamedFields;

        return remaining > 0
            ? $"{stem} ({string.Join(", ", named)} +{remaining} more)."
            : $"{stem} ({string.Join(", ", named)}).";
    }

    /// <summary>
    /// Turns a property identifier into words: <c>PartnerTypeId</c> reads "Partner Type",
    /// <c>AssigneeUserId</c> reads "Assignee".
    /// <para>
    /// Derived rather than mapped, which is the position <c>partner-audit-trail</c> already fixed for action
    /// codes: a derivation covers fields nobody has written yet, where a lookup table has to be maintained
    /// forever and rots the first time it is not. It is imperfect on some identifiers — <c>TargetQty</c> reads
    /// "Target Qty" — and that is the accepted cost.
    /// </para>
    /// <para>
    /// The trailing <c>UserId</c>/<c>Id</c> goes because it names the storage, not the thing: a reader wants to
    /// know the manager changed, not that a manager <em>id</em> column did. A name that is nothing but the
    /// suffix keeps it, there being no word underneath.
    /// </para>
    /// </summary>
    private static string Humanize(string propertyName)
    {
        var stripped = Strip(propertyName, "UserId") ?? Strip(propertyName, "Id") ?? propertyName;

        var words = new StringBuilder(stripped.Length + 8);
        foreach (var character in stripped)
        {
            if (char.IsUpper(character) && words.Length > 0)
            {
                words.Append(' ');
            }

            words.Append(character);
        }

        return words.ToString();
    }

    /// <summary>The name without the suffix, or <c>null</c> if it does not end in it — or if removing it would
    /// leave nothing.</summary>
    private static string? Strip(string propertyName, string suffix) =>
        propertyName.Length > suffix.Length && propertyName.EndsWith(suffix, StringComparison.Ordinal)
            ? propertyName[..^suffix.Length]
            : null;
}
