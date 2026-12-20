using Talim.Erp.Srm.Domain.Projects.Enums;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>
/// Every project count, as the database returns them: raw numbers keyed by the value they belong to, with none of
/// the response's decisions applied yet — no seeded members, no ordering, no catalogue names.
/// </summary>
/// <param name="Total">Every project, in any status.</param>
/// <param name="Paused">Projects currently paused.</param>
/// <param name="Delayed">Projects delayed at the instant the count was taken, per the domain's one delay rule.</param>
/// <param name="Beneficiaries">The sum of beneficiary counts, nulls contributing zero. A <c>long</c> because a sum
/// of <c>int</c> columns is not bounded by <c>int</c> — a portfolio reaching two billion people is implausible,
/// but a silent overflow is not the way to find that out.</param>
/// <param name="TargetQuantity">The sum of target quantities, on the same terms.</param>
/// <param name="ByStatus">Partition — sums to <paramref name="Total"/>.</param>
/// <param name="ByPriority">Partition — sums to <paramref name="Total"/>.</param>
/// <param name="ByType">Partition keyed by ProjectTypes row id — sums to <paramref name="Total"/>.</param>
/// <param name="ByCountry">Partition keyed by Countries row id — one country per project, so it sums to
/// <paramref name="Total"/>.</param>
public sealed record ProjectStatisticCounts(
    int Total,
    int Paused,
    int Delayed,
    long Beneficiaries,
    long TargetQuantity,
    IReadOnlyDictionary<ProjectStatus, int> ByStatus,
    IReadOnlyDictionary<ProjectPriority, int> ByPriority,
    IReadOnlyDictionary<Guid, int> ByType,
    IReadOnlyDictionary<Guid, int> ByCountry);
