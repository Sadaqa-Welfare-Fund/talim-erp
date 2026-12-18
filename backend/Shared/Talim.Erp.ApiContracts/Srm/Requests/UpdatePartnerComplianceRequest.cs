namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>
/// Full-replace update of a partner's assessment — what we make of the partner, as opposed to what it is.
/// The target id comes from the route, not the body.
/// <para>
/// <c>DueDiligenceStatus</c> is required: it is a process someone worked through, and defaulting an omitted
/// one would silently undo that work. The rest is optional and replaced — an omitted collection or summary is
/// cleared.
/// </para>
/// <para>
/// <c>RiskLevel</c> is NOT settable: it is derived from the assessment score and moves only when a rating does.
/// </para>
/// <para>
/// The profile (name, contact, address, partner type, countries, languages, served program areas, bank
/// accounts) is not settable here; nor are approval, MoU or the lifecycle status, which are acts with their
/// own endpoints rather than fields.
/// </para>
/// </summary>
public sealed record UpdatePartnerComplianceRequest(
    string DueDiligenceStatus,
    string? RecommendationSummary = null,
    IReadOnlyList<Guid>? RedFlagIds = null,
    IReadOnlyList<PartnerProgramAreaRequest>? ProgramAreaJudgements = null);
