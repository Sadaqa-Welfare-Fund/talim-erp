using Talim.Erp.Srm.Domain.Partners.Enums;

namespace Talim.Erp.Srm.Domain.Partners.Aggregates;

/// <summary>A program-area assignment on the construction input: the referenced program-area id plus its role.</summary>
public sealed record PartnerProgramAreaAssignment(Guid ProgramAreaId, ProgramAreaRole Role);
