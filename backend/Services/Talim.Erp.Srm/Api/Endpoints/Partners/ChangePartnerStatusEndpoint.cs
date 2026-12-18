using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Partners.Commands.ChangePartnerStatus;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Partners;

public sealed class ChangePartnerStatusEndpoint(IMediator mediator)
    : Endpoint<ChangePartnerStatusRequest, Results<Ok<PartnerResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put(PartnerApiRoutes.ChangeStatus);
        Policies(PermissionPolicy.For(SrmPermissions.Partners.Manage));
        Tags("Partners");
        Summary(s => s.Summary = "Changes a partner's status through a guarded lifecycle transition.");
    }

    public override async Task<Results<Ok<PartnerResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        ChangePartnerStatusRequest req, CancellationToken ct)
    {
        var command = new ChangePartnerStatusCommand(Route<Guid>("id"), req.Status);

        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(PartnerMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
