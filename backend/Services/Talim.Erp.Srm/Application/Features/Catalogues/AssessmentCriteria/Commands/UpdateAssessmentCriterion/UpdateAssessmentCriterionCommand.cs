using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Commands.UpdateAssessmentCriterion;

/// <summary>Full-replace of a criterion's editable fields. No partner type id: the parent link is immutable,
/// so there is nothing to send and nothing to disagree with.</summary>
public sealed record UpdateAssessmentCriterionCommand(Guid Id, string Name, bool IsActive)
    : IRequest<Result<AssessmentCriterionDto>>, ITransactional;
