using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;

namespace Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Commands.CreateAssessmentCriteria;

/// <summary>Bulk create: a list of criterion names for one partner type, skip-existing + de-duplicated
/// (idempotent). The partner type comes from the route, not the payload.</summary>
public sealed record CreateAssessmentCriteriaCommand(Guid PartnerTypeId, IReadOnlyList<string> Names)
    : IRequest<Result>, ITransactional;
