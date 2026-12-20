namespace Talim.Erp.Srm.Infrastructure.Search;

/// <summary>What a rebuild changed. <paramref name="Upserted"/> counts rows actually inserted or updated (a row
/// already equal to its projection is skipped and not counted); <paramref name="Deleted"/> counts rows removed.</summary>
public sealed record SearchRebuildReport(int Upserted, int Deleted, TimeSpan Elapsed);
