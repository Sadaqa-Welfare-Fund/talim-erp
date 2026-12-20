namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// The document counts: how large the library is, what it is made of, what it is attached to, and how much it
/// weighs.
/// <para>
/// Follows the SRM statistics shape — <c>Total</c>, then scalars, then breakdowns — and reuses
/// <see cref="StatisticCountResponse"/> for every bucket. The endpoint takes no parameters. There is no tally: a
/// document holds no multi-valued reference.
/// </para>
///
/// <para><b><paramref name="Deleted"/> sits outside the arithmetic.</b> It counts documents no read can see. It
/// is not in <paramref name="Total"/>, not in any partition, and contributes nothing to
/// <paramref name="TotalSizeBytes"/>. Adding it to <paramref name="Total"/> asserts nothing. The note statistics
/// call the same idea <c>retracted</c>: each module reports in its own domain's verb, and notes are retracted
/// where documents are deleted.</para>
///
/// <para><b><paramref name="TotalSizeBytes"/> is a sum, and it covers only what a read can see.</b> A deleted
/// document still occupies storage; this number deliberately does not include it, because the response describes
/// the library a caller can browse rather than the storage bill. Dividing it by <paramref name="Total"/> gives a
/// mean document size.</para>
///
/// <para>
/// There is nothing here for the uploader. A user is an aggregate, so it cannot be an axis, and every document
/// is required to have one, so a scalar would equal <paramref name="Total"/>.
/// </para>
/// </summary>
/// <param name="Total">Every document a read can see. Deleted documents are excluded.</param>
/// <param name="Deleted">Documents marked deleted, counted outside <paramref name="Total"/>.</param>
/// <param name="TotalSizeBytes">The <b>sum</b> of the sizes of the visible documents, in bytes.</param>
/// <param name="ByType">Partition over the document type catalogue; only types in use, ordered by count
/// descending.</param>
/// <param name="ByContentType">Partition over the stored content type — the MIME string the upload sniffer
/// produced — carried as both <c>id</c> and <c>name</c>. Only the types in use appear and no empty members are
/// seeded: the set is closed in code rather than owned by a catalogue, so the response promises no completeness
/// it cannot keep. A client wanting "PDF" rather than <c>application/pdf</c> maps it, as it maps every other
/// name in this capability.</param>
/// <param name="ByOwnerKind">Partition over <b>what kind of thing</b> the document is attached to — Partner,
/// Campaign, Project, Contact, Task, in that order, all five always present. Derived rather than stored: the
/// aggregate holds five nullable reference columns and guarantees exactly one is set, which is what makes this
/// sum to <paramref name="Total"/>. It buckets kinds, not owners.</param>
public sealed record DocumentStatisticsResponse(
    int Total,
    int Deleted,
    long TotalSizeBytes,
    IReadOnlyList<StatisticCountResponse> ByType,
    IReadOnlyList<StatisticCountResponse> ByContentType,
    IReadOnlyList<StatisticCountResponse> ByOwnerKind);
