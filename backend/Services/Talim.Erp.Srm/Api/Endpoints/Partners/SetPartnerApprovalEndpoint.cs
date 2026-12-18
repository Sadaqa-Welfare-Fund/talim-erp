using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Partners.Commands.SetPartnerApproval;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Partners;

public sealed class SetPartnerApprovalEndpoint(IMediator mediator)
    : Endpoint<SetPartnerApprovalRequest, Results<Ok<PartnerResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put(PartnerApiRoutes.Approval);
        Policies(PermissionPolicy.For(SrmPermissions.Partners.Manage));
        Tags("Partners");
        Summary(s => s.Summary = "Approves or revokes a partner for new projects (approval gate).");
    }

    public override async Task<Results<Ok<PartnerResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        SetPartnerApprovalRequest req, CancellationToken ct)
    {
        var command = new SetPartnerApprovalCommand(Route<Guid>("id"), req.Approved, req.Reason);

        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(PartnerMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
