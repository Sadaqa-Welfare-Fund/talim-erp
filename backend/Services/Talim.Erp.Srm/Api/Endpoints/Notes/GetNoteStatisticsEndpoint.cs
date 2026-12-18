using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Notes.Mappers;
using Talim.Erp.Srm.Application.Features.Notes.Queries.GetNoteStatistics;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Notes;

public sealed class GetNoteStatisticsEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<NoteStatisticsResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(NoteApiRoutes.Statistics);
        Policies(PermissionPolicy.For(SrmPermissions.Notes.Read));
        Tags("Notes");
        Summary(s => s.Summary =
            "Note counts: the total a read can see, the split by what kind of thing each note was written "
            + "against (partner, campaign, project, contact, task — all five always present, summing to the "
            + "total), and how many notes have been retracted. `retracted` counts notes no read can see: it is "
            + "NOT part of `total` and not a subset of it, so adding the two together asserts nothing. Takes no "
            + "parameters; filters and paging sent anyway are ignored, not rejected.");
    }

    public override async Task<Results<Ok<NoteStatisticsResponse>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var result = await _mediator.Send(new GetNoteStatisticsQuery(), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(NoteMappers.ToStatisticsResponse(result.Value)),
            _ => result.ToProblem(),
        };
    }
}
