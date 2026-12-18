using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Domain.Documents.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Search;

/// <summary>
/// Rebuilds the index through <see cref="SearchProjector"/> — the same runtime SQL the capture path runs, so there
/// is no second copy of the projection to drift. Per searchable type, two keyset walks in <c>Id</c> order:
/// <list type="number">
///   <item>every source id, soft-deleted ones included: the upsert writes the live rows and the delete removes the
///   rows of soft-deleted ones;</item>
///   <item>every index id whose source row no longer exists at all (hard-deleted, or never existed): the delete
///   removes them.</item>
/// </list>
/// Each batch is its own transaction, so it advisory-locks only its own keys and a live command on the same key
/// serialises with it: whichever commits last projects from a fresh snapshot, and a rebuild never overwrites a
/// fresher row with a stale one. The listing queries only read; nothing touches the change tracker.
/// </summary>
internal sealed class SearchIndexRebuilder(
    SrmDbContext db,
    IOptions<SearchOptions> options,
    TimeProvider timeProvider) : ISearchIndexRebuilder
{
    /// <summary>Every source id of a type, soft-deleted ones included (the projection SQL alone decides what is
    /// live). One entry per <see cref="SrmModule"/>; a missing one fails the rebuild loudly.</summary>
    private static readonly IReadOnlyDictionary<SrmModule, Func<SrmDbContext, IQueryable<Guid>>> SourceIds =
        new Dictionary<SrmModule, Func<SrmDbContext, IQueryable<Guid>>>
        {
            [SrmModule.Partners] = c => c.Partners.IgnoreQueryFilters().Select(s => s.Id),
            [SrmModule.Contacts] = c => c.Contacts.IgnoreQueryFilters().Select(s => s.Id),
            [SrmModule.Campaigns] = c => c.Campaigns.IgnoreQueryFilters().Select(s => s.Id),
            [SrmModule.Projects] = c => c.Projects.IgnoreQueryFilters().Select(s => s.Id),
            [SrmModule.Tasks] = c => c.Set<TaskItem>().IgnoreQueryFilters().Select(s => s.Id),
            [SrmModule.Notes] = c => c.Set<Note>().IgnoreQueryFilters().Select(s => s.Id),
            [SrmModule.Documents] = c => c.Set<Document>().IgnoreQueryFilters().Select(s => s.Id),
        };

    private readonly SrmDbContext _db = db;
    private readonly int _batchSize = options.Value.RebuildBatchSize;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async Task<SearchRebuildReport> RebuildAsync(CancellationToken ct)
    {
        var started = _timeProvider.GetTimestamp();
        var counts = default(SearchProjectionCounts);

        foreach (var type in SearchProjectionSql.ByType.Keys.OrderBy(t => t.Value))
        {
            var sources = SourceIds.TryGetValue(type, out var source)
                ? source
                : throw new InvalidOperationException($"No source id query for searchable type {type.Name}.");

            counts += await WalkAsync(type, () => sources(_db), ct);

            // The source query is built outside the lambda so EF inlines it as a NOT EXISTS subquery.
            var name = type.Name;
            var existing = sources(_db);
            counts += await WalkAsync(
                type,
                () => _db.SearchDocuments
                    .Where(d => d.EntityType == name && !existing.Contains(d.EntityId))
                    .Select(d => d.EntityId),
                ct);
        }

        return new SearchRebuildReport(counts.Upserted, counts.Deleted, _timeProvider.GetElapsedTime(started));
    }

    /// <summary>Walks <paramref name="ids"/> in <c>Id</c> order, a batch at a time, projecting each batch in its
    /// own transaction. Keyset paging, so rows deleted by an earlier batch never shift a later one.</summary>
    private async Task<SearchProjectionCounts> WalkAsync(
        SrmModule type, Func<IQueryable<Guid>> ids, CancellationToken ct)
    {
        var counts = default(SearchProjectionCounts);
        Guid? after = null;

        while (true)
        {
            var query = ids();
            if (after is { } cursor)
            {
                query = query.Where(id => id > cursor);
            }

            var batch = await query.OrderBy(id => id).Take(_batchSize).ToListAsync(ct);
            if (batch.Count == 0)
            {
                return counts;
            }

            await using (var transaction = await _db.Database.BeginTransactionAsync(ct))
            {
                counts += await SearchProjector.ProjectAsync(
                    _db.Database, batch.Select(id => new SearchKey(type, id)).ToArray(), ct);
                await transaction.CommitAsync(ct);
            }

            if (batch.Count < _batchSize)
            {
                return counts;
            }

            after = batch[^1];
        }
    }
}
