using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Projects.Commands.CreateProject;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Projects;

public sealed class CreateProjectEndpoint(IMediator mediator)
    : Endpoint<CreateProjectRequest, Results<Created<ProjectResponse>, ValidationProblem, ProblemHttpResult>>
{
    public override void Configure()
    {
        Post(ProjectApiRoutes.Create);
        Policies(PermissionPolicy.For(SrmPermissions.Projects.Manage));
        Tags("Projects");
        Summary(s => s.Summary = "Creates a project (server-generates the code, born Draft).");
    }

    public override async Task<Results<Created<ProjectResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CreateProjectRequest req, CancellationToken ct)
    {
        var command = new CreateProjectCommand(
            req.Title, req.ProjectTypeId, req.CampaignId, req.PartnerId, req.CountryId, req.Year, req.IsOngoing, req.StartDate, req.EndDate,
            req.Priority, req.CurrencyId, req.ExchangeRateToBase, req.CityId, req.Description, req.ManagerUserId,
            req.TargetQty, req.BeneficiaryCount, req.TagIds);
        var result = await mediator.Send(command, ct);
        return result.Status switch
        {
            // Built from the base rather than by substituting into the Get template: the template's id segment
            // carries a route constraint, so a placeholder replace would match nothing and quietly emit a
            // Location header still holding the placeholder.
            ResultStatus.Ok => TypedResults.Created(
                $"{ProjectApiRoutes.Base}/{result.Value.Id}", ProjectMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
