namespace Talim.Erp.Srm.Infrastructure.Search;

/// <summary>Rows affected by one projection pass: upserts that actually wrote, and deletes.</summary>
internal readonly record struct SearchProjectionCounts(int Upserted, int Deleted)
{
    public static SearchProjectionCounts operator +(SearchProjectionCounts left, SearchProjectionCounts right) =>
        new(left.Upserted + right.Upserted, left.Deleted + right.Deleted);
}
