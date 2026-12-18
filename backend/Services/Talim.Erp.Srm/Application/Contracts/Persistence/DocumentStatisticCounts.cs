using Talim.Erp.Srm.Domain.Documents.Enums;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>
/// Every document count, as the database returns them: raw numbers keyed by the value they belong to, with none
/// of the response's decisions applied yet — no seeded members, no ordering, no catalogue names.
/// </summary>
/// <param name="Total">Every document a read can see. Deleted documents are excluded, by the query filter.</param>
/// <param name="Deleted">Documents marked deleted. Counted <b>outside</b> <paramref name="Total"/>, outside every
/// partition and outside <paramref name="TotalSizeBytes"/>: it is a fact about the record, not a subset of the
/// library, and no sum here involves it.</param>
/// <param name="TotalSizeBytes">The sum of the visible documents' sizes. A <c>long</c> because the column is one
/// and a sum of them is not bounded by <c>int</c> — a library of a few thousand files passes that in a day.</param>
/// <param name="ByType">Partition keyed by DocumentTypes row id — sums to <paramref name="Total"/>.</param>
/// <param name="ByContentType">Partition keyed by the stored MIME string — sums to <paramref name="Total"/>. No
/// catalogue owns these values; they are what the upload sniffer produced.</param>
/// <param name="ByOwnerKind">Partition over the derived owner kind — sums to <paramref name="Total"/> because the
/// aggregate guarantees exactly one owner per document.</param>
public sealed record DocumentStatisticCounts(
    int Total,
    int Deleted,
    long TotalSizeBytes,
    IReadOnlyDictionary<Guid, int> ByType,
    IReadOnlyDictionary<string, int> ByContentType,
    IReadOnlyDictionary<DocumentOwnerKind, int> ByOwnerKind);
