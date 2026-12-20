using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Projects.Aggregates;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>Bespoke Project repository. A project's one child collection is its tag links; its
/// type/currency/campaign/partner/country are scalar FKs, loaded with the root.</summary>
public interface IProjectRepository : IRepository<Project>, IReadRepository<Project>
{
    /// <summary>
    /// One project with its tag links loaded. Every path that reads a full project or writes one uses this, never
    /// <c>GetByIdAsync</c>: that loads the root alone, so <c>SetTags</c> would see every held tag as new, and a
    /// response built from it would name no tags.
    /// </summary>
    Task<Project?> GetWithTagsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The project rows for the supplied ids, in one lookup — so a read that references projects can
    /// name them for a whole page without a query per row. Takes a set rather than a single id for that reason;
    /// a caller checking one id's existence passes a set of one, the way the create handlers do. Does not
    /// filter by status: a task attached to a cancelled project must still read back with that project's
    /// title.</summary>
    Task<IReadOnlyList<Project>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);

    /// <summary>
    /// Every project statistic in one call: the scalars, the two sums and the four partitions, each computed by
    /// the database.
    /// <para>
    /// One method rather than one per axis, as the partner and contact statistics are: with this many axes, a
    /// method each would be as many signatures and as many chances for a handler to forget one, and returning
    /// them together keeps the query count an implementation detail.
    /// </para>
    /// <para>
    /// <paramref name="nowUtc"/> is a parameter rather than a clock read here because the instant belongs to the
    /// caller: the handler owns the <c>TimeProvider</c>, and a test can then count delay at a chosen moment
    /// instead of arranging for the wall clock to cooperate. The delay rule itself is the domain's — this passes
    /// <c>Project.DelayedAsOf</c> to the database, so the aggregate count and the list's per-row flag cannot
    /// diverge.
    /// </para>
    /// <para>
    /// Takes no filter because project statistics take no parameters. Project is audited rather than
    /// soft-deletable, so there is no query filter in play either.
    /// </para>
    /// </summary>
    Task<ProjectStatisticCounts> GetStatisticsAsync(DateTimeOffset nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// The current user's project dashboard: how many they manage, how many are active and how many delayed,
    /// and the next few reaching their end date within the window. Scoped to <paramref name="managerUserId"/>.
    /// The delayed count reuses <c>Project.DelayedAsOf</c>; the due-soon list is materialised and its status
    /// name resolved in memory.
    /// </summary>
    Task<MineProjectOverview> GetMineOverviewAsync(
        Guid managerUserId,
        DateTimeOffset nowUtc,
        DateTimeOffset dueSoonUntil,
        int dueSoonTake,
        CancellationToken cancellationToken);

    /// <summary>
    /// The current user's calendar projects: managed by <paramref name="managerUserId"/>, with an end date inside
    /// the half-open window <c>[from, to)</c> (an ongoing project, with none, never appears), not
    /// Completed/Rejected/Cancelled. Loaded untracked and mapped in memory, so <c>IsOverdue</c> is
    /// <c>Project.IsDelayed(nowUtc)</c> itself — a paused project is never overdue.
    /// </summary>
    Task<IReadOnlyList<MeCalendarRow>> GetMineCalendarAsync(
        Guid managerUserId,
        DateTimeOffset from,
        DateTimeOffset to,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken);
}
