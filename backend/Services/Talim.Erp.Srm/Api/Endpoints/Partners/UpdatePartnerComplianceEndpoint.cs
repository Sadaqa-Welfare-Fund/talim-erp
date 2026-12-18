using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartnerCompliance;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Partners;

/// <summary>
/// Replaces a partner's assessment in full. Same permission as the profile update — the split is about what a
/// payload coherently means, not about who may write it.
/// </summary>
public sealed class UpdatePartnerComplianceEndpoint(IMediator mediator)
    : Endpoint<UpdatePartnerComplianceRequest, Results<Ok<PartnerResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put(PartnerApiRoutes.Compliance);
        Policies(PermissionPolicy.For(SrmPermissions.Partners.Manage));
        Tags("Partners");
        Summary(s => s.Summary =
            "Replaces a partner's compliance assessment in full: recommendation summary, red flags, "
            + "program-area judgements and due-diligence status. The risk level is derived from the "
            + "assessment score and is not part of this write.");
    }

    public override async Task<Results<Ok<PartnerResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        UpdatePartnerComplianceRequest req, CancellationToken ct)
    {
        var command = new UpdatePartnerComplianceCommand(
            Route<Guid>("id"),
            req.DueDiligenceStatus,
            req.RecommendationSummary,
            req.RedFlagIds,
            req.ProgramAreaJudgements?
                .Select(p => new UpdatePartnerComplianceProgramAreaInput(p.ProgramAreaId, p.Role))
                .ToList());

        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(PartnerMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
