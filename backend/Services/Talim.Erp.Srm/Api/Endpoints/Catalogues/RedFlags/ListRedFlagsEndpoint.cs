using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Mappers;
using Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Queries.ListRedFlags;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.RedFlags;

public sealed class ListRedFlagsEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<IReadOnlyCollection<RedFlagResponse>>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(CatalogueApiRoutes.RedFlags.List);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Read));
        Tags("Catalogues");
        Summary(s => s.Summary = "Lists red flags, optionally filtered to active only.");
    }

    public override async Task<Results<Ok<IReadOnlyCollection<RedFlagResponse>>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var result = await _mediator.Send(new ListRedFlagsQuery(Query<bool?>("activeOnly", isRequired: false)), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok<IReadOnlyCollection<RedFlagResponse>>(
                result.Value.Select(RedFlagMappers.ToResponse).ToList()),
            _ => result.ToProblem(),
        };
    }
}
