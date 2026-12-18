using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Partners.Commands.SignPartnerMou;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Partners;

public sealed class SignPartnerMouEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<PartnerResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post(PartnerApiRoutes.Mou);
        Policies(PermissionPolicy.For(SrmPermissions.Partners.Manage));
        Tags("Partners");
        Summary(s => s.Summary = "Records a partner's MoU signature (one-way).");
    }

    public override async Task<Results<Ok<PartnerResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var command = new SignPartnerMouCommand(Route<Guid>("id"));

        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(PartnerMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
