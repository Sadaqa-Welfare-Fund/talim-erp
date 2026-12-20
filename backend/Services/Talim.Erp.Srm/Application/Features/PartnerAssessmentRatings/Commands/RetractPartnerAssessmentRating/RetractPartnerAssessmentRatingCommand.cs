using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;

namespace Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Commands.RetractPartnerAssessmentRating;

/// <summary>Withdraws a rating its author regrets. The actor is not on the command — it comes from the
/// authenticated request inside the handler, the same place the author was written from.</summary>
public sealed record RetractPartnerAssessmentRatingCommand(Guid Id) : IRequest<Result>, ITransactional;
