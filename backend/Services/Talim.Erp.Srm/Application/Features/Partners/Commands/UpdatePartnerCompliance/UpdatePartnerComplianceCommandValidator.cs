using Ardalis.SmartEnum;
using FluentValidation;
using Talim.Erp.Srm.Domain.Partners.Enums;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartnerCompliance;

/// <summary>
/// Stateless validation of a compliance update: SmartEnum membership (risk level, due-diligence status),
/// program-area role names, and the summary's length. Catalogue reference existence (program-area and
/// red-flag ids) is checked in the handler.
/// </summary>
public sealed class UpdatePartnerComplianceCommandValidator : AbstractValidator<UpdatePartnerComplianceCommand>
{
    public UpdatePartnerComplianceCommandValidator()
    {
        RuleFor(c => c.Id)
            .NotEmpty();

        // Required, unlike every other field here: defaulting an omitted status would roll a partner's due
        // diligence back to NotStarted and announce a regression nobody performed.
        RuleFor(c => c.DueDiligenceStatus)
            .NotEmpty()
            .WithMessage("Due-diligence status is required.");

        RuleFor(c => c.DueDiligenceStatus)
            .Must(status => SmartEnum<DueDiligenceStatus>.TryFromName(status, ignoreCase: true, out _))
            .When(c => !string.IsNullOrWhiteSpace(c.DueDiligenceStatus))
            .WithMessage("'{PropertyValue}' is not a valid DueDiligenceStatus.");

        RuleFor(c => c.RecommendationSummary)
            .MaximumLength(2000);

        // A judgement is ours to make; Serves is the partner's own claim and travels in the profile's
        // ServedProgramAreaIds. This rule is what produces the 400 — the aggregate's guard is only the backstop.
        RuleForEach(c => c.ProgramAreaJudgements)
            .Must(pa => SmartEnum<ProgramAreaRole>.TryFromName(pa.Role, ignoreCase: true, out var role)
                        && role != ProgramAreaRole.Serves)
            .WithMessage("'{PropertyValue}' is not a valid program-area judgement (RecommendedFor | CautionFor | AvoidFor).");

        // An empty id is not a reference. Without this the id reaches the join table's foreign key and fails at
        // insert, because the handler's existence check skips empty ids rather than rejecting them.
        RuleForEach(c => c.ProgramAreaJudgements)
            .Must(pa => pa.ProgramAreaId != Guid.Empty)
            .WithMessage("A program-area judgement requires a program-area id.");
    }
}
