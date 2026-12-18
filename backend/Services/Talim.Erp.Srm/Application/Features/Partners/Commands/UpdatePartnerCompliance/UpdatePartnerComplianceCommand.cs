using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartnerCompliance;

/// <summary>A program-area judgement supplied when updating a partner's compliance: the area id plus the role
/// name (RecommendedFor | CautionFor | AvoidFor). <c>Serves</c> is rejected — it is the partner's own claim,
/// not our judgement, and travels in the profile's <c>ServedProgramAreaIds</c>. This slice's own type: the
/// assessment and the profile are on divergent paths, so neither borrows the other's shape.</summary>
public sealed record UpdatePartnerComplianceProgramAreaInput(Guid ProgramAreaId, string Role);

/// <summary>
/// Full-replace update of a partner's assessment: recommendation summary, red flags, program-area
/// judgements and due-diligence status. The supplied values become the partner's complete assessment, and an
/// omitted optional value clears it.
/// <para>
/// <c>RiskLevel</c> is NOT settable here. It is derived from the assessment score and moves only when a rating
/// does — see <c>RiskLevel.ForScore</c>.
/// </para>
/// <para>
/// <c>DueDiligenceStatus</c> is required: it is the one field whose default would erase work rather than
/// restate an opinion. The profile, the lifecycle status, the approval and the MoU are not settable here.
/// </para>
/// </summary>
public sealed record UpdatePartnerComplianceCommand(
    Guid Id,
    string DueDiligenceStatus,
    string? RecommendationSummary = null,
    IReadOnlyList<Guid>? RedFlagIds = null,
    IReadOnlyList<UpdatePartnerComplianceProgramAreaInput>? ProgramAreaJudgements = null)
    : IRequest<Result<PartnerDto>>, ITransactional;
