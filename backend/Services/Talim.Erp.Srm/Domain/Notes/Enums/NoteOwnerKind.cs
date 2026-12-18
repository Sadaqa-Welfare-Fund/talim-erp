using Ardalis.SmartEnum;
using Talim.Erp.SharedKernel.Catalogues;

namespace Talim.Erp.Srm.Domain.Notes.Enums;

/// <summary>
/// What kind of thing a note was written against. A note names exactly one of these — neither zero nor two —
/// which the aggregate enforces across its five nullable reference columns.
/// <para>
/// <b>Nothing persists this.</b> There is no owner-kind column; the kind is derived from which reference is set.
/// It exists so the set has a defined membership, a defined order and display names in one place — what a stored
/// column would otherwise provide, and what a statistics breakdown over the kind needs.
/// </para>
/// <para>
/// Deliberately <b>not</b> shared with <c>TaskOwnerKind</c>, which carries the same first four members. A note can
/// be written against a task; a task cannot hang off a task. One enum covering both would make the task
/// statistics publish a Task bucket that is always zero, asserting something untrue about the model — a worse
/// trade than four duplicated member declarations.
/// </para>
/// </summary>
public sealed class NoteOwnerKind : SmartEnum<NoteOwnerKind>, ICatalogue
{
    public static readonly NoteOwnerKind Partner = new(nameof(Partner), "Partner", 1);
    public static readonly NoteOwnerKind Campaign = new(nameof(Campaign), "Campaign", 2);
    public static readonly NoteOwnerKind Project = new(nameof(Project), "Project", 3);
    public static readonly NoteOwnerKind Contact = new(nameof(Contact), "Contact", 4);
    public static readonly NoteOwnerKind Task = new(nameof(Task), "Task", 5);

    private NoteOwnerKind(string name, string displayName, int value) : base(name, value)
    {
        DisplayName = displayName;
    }

    public string Id => Name;

    public string DisplayName { get; }
}
