using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Mappers;
using Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Queries.GetRedFlag;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.RedFlags;

public sealed class GetRedFlagEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<RedFlagResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(CatalogueApiRoutes.RedFlags.Get);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Read));
        Tags("Catalogues");
        Summary(s => s.Summary = "Gets a red flag by id.");
    }

    public override async Task<Results<Ok<RedFlagResponse>, ProblemHttpResult>> ExecuteAsync(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetRedFlagQuery(Route<Guid>("id")), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(RedFlagMappers.ToResponse(result.Value)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
