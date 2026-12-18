using Ardalis.SmartEnum;
using Talim.Erp.SharedKernel.Catalogues;

namespace Talim.Erp.Srm.Domain.Tasks.Enums;

/// <summary>
/// What kind of thing a task hangs off. A task names exactly one of these — neither zero nor two — which the
/// aggregate enforces across its four nullable reference columns.
/// <para>
/// Unlike every other SmartEnum in this module, <b>nothing persists this</b>: there is no owner-kind column, and
/// the kind is derived from which reference is set. It exists so the set has a defined membership, a defined
/// order, and display names in one place — which a statistics breakdown over the kind needs and cannot take from
/// a column that does not exist.
/// </para>
/// <para>
/// It is not a way to reach the owner. Which partner or which project owns a task is a reference into another
/// aggregate; this is only the answer to "what sort of thing is it".
/// </para>
/// </summary>
public sealed class TaskOwnerKind : SmartEnum<TaskOwnerKind>, ICatalogue
{
    public static readonly TaskOwnerKind Partner = new(nameof(Partner), "Partner", 1);
    public static readonly TaskOwnerKind Campaign = new(nameof(Campaign), "Campaign", 2);
    public static readonly TaskOwnerKind Project = new(nameof(Project), "Project", 3);
    public static readonly TaskOwnerKind Contact = new(nameof(Contact), "Contact", 4);

    private TaskOwnerKind(string name, string displayName, int value) : base(name, value)
    {
        DisplayName = displayName;
    }

    public string Id => Name;

    public string DisplayName { get; }
}
