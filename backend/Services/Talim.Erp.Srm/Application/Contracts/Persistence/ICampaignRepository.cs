using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.Enums;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>
/// Bespoke Campaign repository. A campaign's one child collection is its tag links; its type is a scalar FK and
/// its period an owned value object, both loaded with the root.
/// </summary>
public interface ICampaignRepository : IRepository<Campaign>, IReadRepository<Campaign>
{
    /// <summary>
    /// One campaign with its tag links loaded. Every path that reads a full campaign or writes one uses this, never
    /// <c>GetByIdAsync</c>: that loads the root alone, so <c>SetTags</c> would see every held tag as new, and a
    /// response built from it would name no tags.
    /// </summary>
    Task<Campaign?> GetWithTagsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// The campaign rows for the supplied ids, in one lookup — what a read needs to name a campaign it
    /// references, resolved for a whole page rather than one row at a time.
    /// <para>
    /// Does **not** filter by status or archived state: a project under a closed or archived campaign must
    /// still read back with that campaign's name, on the same terms as a catalogue reference to a retired row.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<Campaign>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);

    /// <summary>
    /// The number of campaigns in each status, over every campaign there is, counted by the database in one
    /// grouped aggregate.
    /// <para>
    /// It takes no specification because the statistics it serves take no filters: there is nothing to narrow,
    /// and a specification carrying no criteria would describe nothing. It lives here rather than being expressed
    /// as one anyway because a grouped projection is not something Ardalis specifications describe — they filter,
    /// order and page an aggregate, they do not reshape it.
    /// </para>
    /// <para>
    /// Only the statuses actually present are returned: filling in the statuses with no rows is a decision about
    /// the response, made where the response is built, not a fact the database can state. The counted set is
    /// whatever an ordinary read sees — Campaign is not soft-deletable, so a deleted campaign is simply gone, and
    /// this path adds no predicate of its own either way.
    /// </para>
    /// </summary>
    Task<IReadOnlyDictionary<CampaignStatus, int>> CountByStatusAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The current user's campaign dashboard: how many they manage, how many are active and how many delayed,
    /// and the next few reaching their end date within the window. Scoped to <paramref name="managerUserId"/>.
    /// Active = non-terminal (not Completed/Archived); delayed = <c>Campaign.DelayedAsOf</c> (past end date and
    /// non-terminal). The due-soon list is materialised and
    /// its status name resolved in memory.
    /// </summary>
    Task<MineCampaignOverview> GetMineOverviewAsync(
        Guid managerUserId,
        DateTimeOffset nowUtc,
        DateTimeOffset dueSoonUntil,
        int dueSoonTake,
        CancellationToken cancellationToken);

    /// <summary>
    /// The current user's calendar campaigns: managed by <paramref name="managerUserId"/>, with an end date inside
    /// the half-open window <c>[from, to)</c>, not Completed/Archived. Loaded untracked and mapped in memory, so
    /// <c>IsOverdue</c> is <c>Campaign.IsDelayed(nowUtc)</c> itself.
    /// </summary>
    Task<IReadOnlyList<MeCalendarRow>> GetMineCalendarAsync(
        Guid managerUserId,
        DateTimeOffset from,
        DateTimeOffset to,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken);
}
