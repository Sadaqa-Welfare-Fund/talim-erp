using Talim.Erp.Srm.Domain.Partners.Enums;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>
/// Every partner count, as the database returns them: raw numbers keyed by the value they belong to, with none of
/// the response's decisions applied yet.
/// <para>
/// What is deliberately absent is what the handler adds: the members of a closed axis that have no rows (the
/// database cannot report a group that does not exist), the ordering of the open axes, and the catalogue names —
/// the ids alone come back here. Keeping those out means this record states facts and the handler states
/// presentation, so a change to either does not disturb the other.
/// </para>
/// <para>
/// It arrives whole from one repository call. The number of queries behind that call is an implementation detail,
/// free to collapse without touching the handler, the response or any test.
/// </para>
/// </summary>
/// <param name="Total">Every partner, in any status.</param>
/// <param name="Flagged">Partners carrying at least one red flag, counted once each however many they carry.</param>
/// <param name="MouSigned">Partners whose MoU is signed.</param>
/// <param name="ApprovedForNewProjects">Partners currently approved for new projects.</param>
/// <param name="ByStatus">Partition — sums to <paramref name="Total"/>.</param>
/// <param name="ByRiskLevel">Partition — sums to <paramref name="Total"/>.</param>
/// <param name="ByDueDiligenceStatus">Partition — sums to <paramref name="Total"/>.</param>
/// <param name="ByType">Partition keyed by PartnerTypes row id — sums to <paramref name="Total"/>.</param>
/// <param name="WithRedFlag">Tally keyed by RedFlags row id. A partner appears once per flag it carries, so this
/// does not sum to <paramref name="Total"/>.</param>
/// <param name="WithOperatingCountry">Tally keyed by Countries row id, over the countries a partner operates in —
/// not the head-office country on its address. Does not sum to <paramref name="Total"/>.</param>
public sealed record PartnerStatisticCounts(
    int Total,
    int Flagged,
    int MouSigned,
    int ApprovedForNewProjects,
    IReadOnlyDictionary<PartnerStatus, int> ByStatus,
    IReadOnlyDictionary<RiskLevel, int> ByRiskLevel,
    IReadOnlyDictionary<DueDiligenceStatus, int> ByDueDiligenceStatus,
    IReadOnlyDictionary<Guid, int> ByType,
    IReadOnlyDictionary<Guid, int> WithRedFlag,
    IReadOnlyDictionary<Guid, int> WithOperatingCountry);
