using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Commands.CreatePartnerAssessmentRating;

/// <summary>One entry of a submission: the criterion judged, the score, and the evidence behind it.</summary>
public sealed record CreatePartnerAssessmentRatingItem(
    Guid AssessmentCriterionId,
    int Score,
    string? Comment);

/// <summary>
/// Records one submission of judgements about a partner — one entry or many, recorded together or not at all.
/// <para>
/// <c>RatedByUserId</c> is nullable on the command and required on the aggregate: the endpoint supplies
/// whatever the request resolved to, and the validator turns "nobody" into a readable 400 rather than a rating
/// recorded under no one. It sits at the command level rather than on each entry because there is one author
/// per request — the authenticated caller — and an entry able to name its own would be an entry able to name
/// somebody else's.
/// </para>
/// <para>
/// The command declares its own item record rather than reusing the wire request's. AGENTS.md §3 makes a slice
/// own its whole inbound shape, and the two are free to diverge: the wire shape answers to clients, this one to
/// the handler.
/// </para>
/// </summary>
public sealed record CreatePartnerAssessmentRatingCommand(
    Guid PartnerId,
    IReadOnlyList<CreatePartnerAssessmentRatingItem> Ratings,
    Guid? RatedByUserId) : IRequest<Result<IReadOnlyList<PartnerAssessmentRatingDto>>>, ITransactional;
