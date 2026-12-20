using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Notes.Commands.RetractNote;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Notes;

public sealed class RetractNoteEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<NoContent, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Delete(NoteApiRoutes.Delete);
        Policies(PermissionPolicy.For(SrmPermissions.Notes.Manage));
        Tags("Notes");
        Summary(s => s.Summary =
            "Retracts a note. Only its author may retract it; anybody else is refused with a 403. The row survives, hidden from every read.");
    }

    public override async Task<Results<NoContent, ProblemHttpResult>> ExecuteAsync(CancellationToken ct)
    {
        var result = await _mediator.Send(new RetractNoteCommand(Route<Guid>("id")), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.NoContent(),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            ResultStatus.Forbidden => result.ToProblem(StatusCodes.Status403Forbidden),
            _ => result.ToProblem(),
        };
    }
}
