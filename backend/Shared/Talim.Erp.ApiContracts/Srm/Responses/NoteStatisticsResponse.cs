namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// The note counts: how large the record is and what kinds of thing it was written against.
/// <para>
/// Follows the SRM statistics shape — <c>Total</c>, then scalars, then breakdowns — and reuses
/// <see cref="StatisticCountResponse"/> for its one axis. The endpoint takes no parameters. The response is thin
/// because the aggregate is: a note carries a body, an author and one owner, and deliberately no rating,
/// category or flag.
/// </para>
///
/// <para><b><paramref name="Retracted"/> sits outside the arithmetic.</b> It counts notes that no read can see,
/// which is the state a retraction produces. It is <b>not</b> included in <paramref name="Total"/>, does not
/// appear in <paramref name="ByOwnerKind"/>, and is not a subset of either — unlike every other scalar in this
/// capability. <paramref name="Total"/> continues to describe exactly the notes a list can show, and
/// <paramref name="ByOwnerKind"/> continues to sum to it. Adding the two together asserts nothing.</para>
///
/// <para>
/// Note how this differs from an archived campaign, which <em>is</em> counted in that module's total: an archived
/// campaign is still readable, a retracted note is not. The line is visibility to the module's reads, not how
/// final the state feels.
/// </para>
///
/// <para>
/// There is nothing here for the author. A user is an aggregate, so it cannot be an axis, and every note is
/// required to have one, so a scalar would equal <paramref name="Total"/> — the list filters by author, this
/// deliberately does not.
/// </para>
/// </summary>
/// <param name="Total">Every note a read can see. Retracted notes are excluded.</param>
/// <param name="Retracted">Notes marked deleted by a retraction, counted outside <paramref name="Total"/>.</param>
/// <param name="ByOwnerKind">Partition over <b>what kind of thing</b> the note was written against — Partner,
/// Campaign, Project, Contact, Task, in that order, all five always present. Derived rather than stored: a note
/// holds five nullable reference columns and the aggregate guarantees exactly one is set, which is what makes
/// this sum to <paramref name="Total"/>. It buckets kinds, not owners.</param>
public sealed record NoteStatisticsResponse(
    int Total,
    int Retracted,
    IReadOnlyList<StatisticCountResponse> ByOwnerKind);
