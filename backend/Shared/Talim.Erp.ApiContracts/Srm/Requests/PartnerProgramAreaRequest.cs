namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>A partner program-area reference on a write request: program-area id + role name.
/// <para>
/// On <see cref="CreatePartnerRequest"/> the role may be any of Serves | RecommendedFor | CautionFor |
/// AvoidFor. On <see cref="UpdatePartnerComplianceRequest"/> it may not be <c>Serves</c> — that is the
/// partner's own claim, not our judgement, and it travels in <c>ServedProgramAreaIds</c> on the profile.
/// </para>
/// </summary>
public sealed record PartnerProgramAreaRequest(Guid ProgramAreaId, string Role);
