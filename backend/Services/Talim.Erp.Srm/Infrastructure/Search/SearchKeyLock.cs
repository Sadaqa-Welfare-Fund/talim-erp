using System.Buffers.Binary;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Npgsql;
using NpgsqlTypes;

namespace Talim.Erp.Srm.Infrastructure.Search;

/// <summary>
/// Serialises projection of the same record across concurrent units of work: each key maps to a
/// transaction-scoped advisory lock in the <c>(int4, int4)</c> keyspace — <c>SrmModule.Value</c> and a 32-bit fold
/// of the id — held until commit, so whichever command commits last re-projects from a snapshot that already
/// contains the other's write.
/// <para>
/// The <c>(int4, int4)</c> space is separate from the bigint keys the migration runner and Wolverine use. A fold
/// collision only adds harmless serialisation, and xact advisory locks are re-entrant within a session.
/// </para>
/// </summary>
internal static class SearchKeyLock
{
    /// <summary>XOR of the id's four 32-bit words. Every byte contributes: GUID v7 leading bytes are a timestamp,
    /// so a truncation would make ids minted in the same millisecond collide.</summary>
    public static int Fold(Guid id)
    {
        Span<byte> bytes = stackalloc byte[16];
        id.TryWriteBytes(bytes);

        return BinaryPrimitives.ReadInt32LittleEndian(bytes[..4])
            ^ BinaryPrimitives.ReadInt32LittleEndian(bytes[4..8])
            ^ BinaryPrimitives.ReadInt32LittleEndian(bytes[8..12])
            ^ BinaryPrimitives.ReadInt32LittleEndian(bytes[12..]);
    }

    /// <summary>Takes every key's lock in one globally ordered statement. Must run inside the transaction whose
    /// commit should release them; outside one the locks are released as soon as the statement ends.</summary>
    public static async Task LockAsync(DatabaseFacade db, IEnumerable<SearchKey> keys, CancellationToken ct)
    {
        var pairs = keys.Select(k => (Class: k.Type.Value, Object: Fold(k.Id))).Distinct().ToArray();
        if (pairs.Length == 0)
        {
            return;
        }

        await db.ExecuteSqlRawAsync(
            SearchProjectionSql.LockKeys,
            [
                new NpgsqlParameter("classes", NpgsqlDbType.Array | NpgsqlDbType.Integer)
                {
                    Value = pairs.Select(p => p.Class).ToArray(),
                },
                new NpgsqlParameter("objects", NpgsqlDbType.Array | NpgsqlDbType.Integer)
                {
                    Value = pairs.Select(p => p.Object).ToArray(),
                },
            ],
            ct);
    }
}
