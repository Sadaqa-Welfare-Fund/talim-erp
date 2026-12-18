using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Application.Features.Partners.Queries.GetPartner;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Partners;

public sealed class GetPartnerEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<PartnerResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(PartnerApiRoutes.Get);
        Policies(PermissionPolicy.For(SrmPermissions.Partners.Read));
        Tags("Partners");
        Summary(s => s.Summary = "Gets a partner by id.");
    }

    public override async Task<Results<Ok<PartnerResponse>, ProblemHttpResult>> ExecuteAsync(CancellationToken ct)
    {
        var id = Route<Guid>("id");
        var result = await _mediator.Send(new GetPartnerQuery(id), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(PartnerMappers.ToResponse(result.Value)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
