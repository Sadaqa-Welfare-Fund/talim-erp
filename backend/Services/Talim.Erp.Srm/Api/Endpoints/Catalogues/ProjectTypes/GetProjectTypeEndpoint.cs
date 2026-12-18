using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Mappers;
using Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Queries.GetProjectType;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.ProjectTypes;

public sealed class GetProjectTypeEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<ProjectTypeResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(CatalogueApiRoutes.ProjectTypes.Get);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Read));
        Tags("Catalogues");
        Summary(s => s.Summary = "Gets a project type by id.");
    }

    public override async Task<Results<Ok<ProjectTypeResponse>, ProblemHttpResult>> ExecuteAsync(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetProjectTypeQuery(Route<Guid>("id")), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(ProjectTypeMappers.ToResponse(result.Value)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
