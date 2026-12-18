using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Mappers;
using Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Queries.ListPartnerTypes;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.PartnerTypes;

public sealed class ListPartnerTypesEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<IReadOnlyCollection<PartnerTypeResponse>>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(CatalogueApiRoutes.PartnerTypes.List);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Read));
        Tags("Catalogues");
        Summary(s => s.Summary = "Lists partner types, optionally filtered to active only.");
    }

    public override async Task<Results<Ok<IReadOnlyCollection<PartnerTypeResponse>>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var result = await _mediator.Send(new ListPartnerTypesQuery(Query<bool?>("activeOnly", isRequired: false)), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok<IReadOnlyCollection<PartnerTypeResponse>>(
                result.Value.Select(PartnerTypeMappers.ToResponse).ToList()),
            _ => result.ToProblem(),
        };
    }
}
