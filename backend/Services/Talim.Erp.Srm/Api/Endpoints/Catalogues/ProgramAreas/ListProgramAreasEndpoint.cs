using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Mappers;
using Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Queries.ListProgramAreas;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.ProgramAreas;

public sealed class ListProgramAreasEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<IReadOnlyCollection<ProgramAreaResponse>>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(CatalogueApiRoutes.ProgramAreas.List);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Read));
        Tags("Catalogues");
        Summary(s => s.Summary = "Lists program areas, optionally filtered to active only.");
    }

    public override async Task<Results<Ok<IReadOnlyCollection<ProgramAreaResponse>>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var result = await _mediator.Send(new ListProgramAreasQuery(Query<bool?>("activeOnly", isRequired: false)), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok<IReadOnlyCollection<ProgramAreaResponse>>(
                result.Value.Select(ProgramAreaMappers.ToResponse).ToList()),
            _ => result.ToProblem(),
        };
    }
}
