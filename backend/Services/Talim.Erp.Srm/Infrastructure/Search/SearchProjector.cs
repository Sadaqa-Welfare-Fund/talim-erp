using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Npgsql;
using NpgsqlTypes;

namespace Talim.Erp.Srm.Infrastructure.Search;

/// <summary>
/// Rewrites the <c>SearchDocuments</c> rows of a set of keys from their source tables: lock the keys, then per type
/// upsert the live rows and delete the rows whose source is gone or soft-deleted. Shared by the pre-commit
/// participant (the keys a unit of work touched) and the rebuild (a batch of ids per type), so there is one
/// projection, not two.
/// <para>
/// Runs on the caller's connection and transaction through raw SQL and never touches the change tracker. The
/// advisory locks it takes are transaction-scoped, so the caller must have a transaction open; it throws otherwise.
/// </para>
/// </summary>
internal static class SearchProjector
{
    /// <returns>The rows the upserts actually wrote (unchanged rows are skipped) and the rows deleted.</returns>
    public static async Task<SearchProjectionCounts> ProjectAsync(
        DatabaseFacade db, IReadOnlyCollection<SearchKey> keys, CancellationToken ct)
    {
        if (keys.Count == 0)
        {
            return default;
        }

        // The advisory locks are transaction-scoped: without a transaction they would be released at the end of
        // the lock statement and the "last committer re-projects" guarantee would be silently lost.
        if (db.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Search projection must run inside a transaction; its advisory locks are transaction-scoped.");
        }

        await SearchKeyLock.LockAsync(db, keys, ct);

        var counts = default(SearchProjectionCounts);
        foreach (var group in keys.GroupBy(k => k.Type).OrderBy(g => g.Key.Value))
        {
            var (upsert, delete) = SearchProjectionSql.ByType[group.Key];
            var ids = group.Select(k => k.Id).Distinct().ToArray();

            var upserted = await db.ExecuteSqlRawAsync(upsert, [Ids(ids)], ct);
            var deleted = await db.ExecuteSqlRawAsync(delete, [Ids(ids)], ct);
            counts += new SearchProjectionCounts(upserted, deleted);
        }

        return counts;
    }

    private static NpgsqlParameter Ids(Guid[] ids) =>
        new("ids", NpgsqlDbType.Array | NpgsqlDbType.Uuid) { Value = ids };
}
