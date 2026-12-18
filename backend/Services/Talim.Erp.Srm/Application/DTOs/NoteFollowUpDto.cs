namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// The task a note caused, as the note carries it: its id, its title, and its status.
/// <para>
/// <strong>Three fields rather than <see cref="TaskRefDto"/>'s two</strong>, and the third is the reason the
/// reference exists. A reader of a note asking "was this followed up?" wants to know whether the follow-up is
/// still outstanding, and an id and a title cannot say. The status is what makes this a reference somebody can
/// act on rather than a link they have to open to learn anything.
/// </para>
/// <para>
/// The status travels as <see cref="CatalogueRefDto"/> — the SmartEnum's { id, name } — matching how
/// <c>TaskDto</c> carries the same value, so the two surfaces cannot disagree about what a status is called.
/// </para>
/// <para>
/// Null on a note is not the same as false on <c>followUpRequired</c>. A note that recorded a required
/// follow-up and has no task to show for it reports the flag true and this null, deliberately: the flag is what
/// the note said at the time, this is what exists now, and collapsing them would rewrite the record.
/// </para>
/// </summary>
public sealed record NoteFollowUpDto(Guid Id, string Title, CatalogueRefDto Status);
