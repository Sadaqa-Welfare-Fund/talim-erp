using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Commands.CreatePartnerAssessmentRating;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

// The wire item and the command item deliberately share a name — they are the same shape addressed to
// different audiences, and AGENTS.md §3 has the slice own its own. Aliased rather than renamed so neither side
// is bent to avoid a collision that exists only in this file, the one place both are in scope.
using CommandRatingItem = Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Commands
    .CreatePartnerAssessmentRating.CreatePartnerAssessmentRatingItem;

namespace Talim.Erp.Srm.Api.Endpoints.PartnerAssessmentRatings;

public sealed class CreatePartnerAssessmentRatingEndpoint(IMediator mediator, ICurrentUserContext currentUser)
    : Endpoint<CreatePartnerAssessmentRatingRequest,
        Results<Created<IReadOnlyList<PartnerAssessmentRatingResponse>>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;
    private readonly ICurrentUserContext _currentUser = currentUser;

    public override void Configure()
    {
        Post(PartnerAssessmentRatingApiRoutes.Create);
        Policies(PermissionPolicy.For(SrmPermissions.Partners.Manage));
        Tags("Partners");
        Summary(s => s.Summary =
            "Records one or more ratings for this partner against its own type's active criteria, as a single " +
            "act of judgement: either every rating in the request is recorded or none is, and a refusal names " +
            "the entry that caused it. Each criterion may appear only once per request, though the same " +
            "criterion may be rated any number of times over successive requests. Append-only — there is no " +
            "edit, so correcting a rating means retracting it and recording another, and only its author may " +
            "retract it. A score of 2 or below requires a comment.");
    }

    public override async Task<
            Results<Created<IReadOnlyList<PartnerAssessmentRatingResponse>>, ValidationProblem, ProblemHttpResult>>
        ExecuteAsync(CreatePartnerAssessmentRatingRequest req, CancellationToken ct)
    {
        // The author is read from the authenticated request, never from the payload — a client that could name
        // the author could record a judgement in somebody else's name, and a rating is append-only, so nothing
        // could correct it afterwards. It would also leave the forged rating retractable only by the user it
        // was attributed to: RetractPartnerAssessmentRatingCommandHandler compares against this same
        // LocalUserId, and the two agreeing is what makes that rule sound rather than merely conventional.
        // Null here means the caller has no mirrored local user yet; the validator turns that into a readable
        // 400 rather than a rating recorded under nobody.
        var command = new CreatePartnerAssessmentRatingCommand(
            Route<Guid>("partnerId"),
            // The wire item is translated to the command's own, rather than handed over: the slice owns its
            // inbound shape (AGENTS.md §3), so the two are free to diverge without dragging each other along.
            // A null Ratings is left null for the validator to refuse, not silently turned into an empty batch.
            req.Ratings?
                .Select(r => new CommandRatingItem(r.AssessmentCriterionId, r.Score, r.Comment))
                .ToList()!,
            _currentUser.LocalUserId);

        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            // The location is the partner's rating list, not any one rating: there is no GET /{id} to point at,
            // a Location header naming a route that 404s would be worse than one naming the list it is now in,
            // and a batch has no single rating to name in the first place.
            ResultStatus.Ok => TypedResults.Created(
                PartnerAssessmentRatingApiRoutes.PartnerBase,
                (IReadOnlyList<PartnerAssessmentRatingResponse>)result.Value
                    .Select(PartnerAssessmentRatingMappers.ToResponse)
                    .ToList()),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
