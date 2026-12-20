namespace Talim.Erp.Srm.Infrastructure.Search;

/// <summary>
/// Rebuilds <c>SearchDocuments</c> from source with the runtime projection SQL: every source row is re-projected
/// and every row whose source is gone or soft-deleted is removed. Safe while live writes run (per-key advisory
/// locks, batch by batch). The seam used by <see cref="SearchIndexRebuildHostedService"/> and by tests.
/// </summary>
public interface ISearchIndexRebuilder
{
    Task<SearchRebuildReport> RebuildAsync(CancellationToken ct);
}
