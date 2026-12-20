namespace Talim.Erp.Srm.Infrastructure.Search;

/// <summary>Settings of the search index rebuild, bound from the <c>Search</c> configuration section.</summary>
public sealed class SearchOptions
{
    public const string SectionName = "Search";

    /// <summary>Upper bound for both delays. Well inside <c>Task.Delay</c>'s ~49.7-day limit, beyond which the
    /// delay would throw outside the per-run error handling and fault the hosted service (stopping the host).</summary>
    public static readonly TimeSpan MaxRebuildDelay = TimeSpan.FromDays(1);

    /// <summary>How long after gateway start the first rebuild runs, so a fresh database is filled quickly without
    /// competing with startup itself. Between zero and <see cref="MaxRebuildDelay"/>.</summary>
    public TimeSpan RebuildInitialDelay { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long after gateway start (not after the first run) the second rebuild runs. It closes the
    /// rolling-deploy window: while this revision migrates and starts, the previous one — which has no change
    /// capture — keeps writing, and a rebuild only at startup would miss those writes. Between zero and
    /// <see cref="MaxRebuildDelay"/>.</summary>
    public TimeSpan RebuildDelayAfterStartup { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Source ids per batch; each batch is one transaction holding that many advisory locks. Must be
    /// positive.</summary>
    public int RebuildBatchSize { get; set; } = 500;
}
