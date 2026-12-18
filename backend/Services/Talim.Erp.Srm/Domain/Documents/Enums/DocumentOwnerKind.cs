using Ardalis.SmartEnum;
using Talim.Erp.SharedKernel.Catalogues;

namespace Talim.Erp.Srm.Domain.Documents.Enums;

/// <summary>
/// What kind of thing a document is attached to. A document names exactly one of these — neither zero nor two —
/// which the aggregate enforces across its five nullable reference columns.
/// <para>
/// <b>Nothing persists this.</b> There is no owner-kind column; the kind is derived from which reference is set.
/// It exists so the set has a defined membership, a defined order and display names in one place — what a stored
/// column would otherwise provide, and what a statistics breakdown over the kind needs.
/// </para>
/// <para>
/// Its five members are identical to <c>NoteOwnerKind</c>'s today, and it is still a separate enum. They are
/// equal by coincidence of what the system currently allows, not by a rule that keeps them equal: a future
/// aggregate could accept notes and refuse file uploads, and a shared enum would then make this module publish a
/// bucket that is empty forever — the same falsehood that kept <c>TaskOwnerKind</c> separate when its set was a
/// subset. Five duplicated declarations buy each module the freedom to gain or lose a kind without changing the
/// other's response. An arch test keeps each enum in step with its own aggregate's columns, which is the risk
/// that actually matters.
/// </para>
/// </summary>
public sealed class DocumentOwnerKind : SmartEnum<DocumentOwnerKind>, ICatalogue
{
    public static readonly DocumentOwnerKind Partner = new(nameof(Partner), "Partner", 1);
    public static readonly DocumentOwnerKind Campaign = new(nameof(Campaign), "Campaign", 2);
    public static readonly DocumentOwnerKind Project = new(nameof(Project), "Project", 3);
    public static readonly DocumentOwnerKind Contact = new(nameof(Contact), "Contact", 4);
    public static readonly DocumentOwnerKind Task = new(nameof(Task), "Task", 5);

    private DocumentOwnerKind(string name, string displayName, int value) : base(name, value)
    {
        DisplayName = displayName;
    }

    public string Id => Name;

    public string DisplayName { get; }
}
