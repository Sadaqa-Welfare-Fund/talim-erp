using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Commands.UpdateProgramArea;
using Talim.Erp.Srm.Application.Features.Catalogues.ProgramAreas.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.ProgramAreas;

public sealed class UpdateProgramAreaEndpoint(IMediator mediator)
    : Endpoint<UpdateProgramAreaRequest, Results<Ok<ProgramAreaResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put(CatalogueApiRoutes.ProgramAreas.Update);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Manage));
        Tags("Catalogues");
        Summary(s => s.Summary = "Replaces a program area's editable fields in full.");
    }

    public override async Task<Results<Ok<ProgramAreaResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        UpdateProgramAreaRequest req, CancellationToken ct)
    {
        var command = new UpdateProgramAreaCommand(Route<Guid>("id"), req.Name, req.Description, req.IsActive);
        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(ProgramAreaMappers.ToResponse(result.Value)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
