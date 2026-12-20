using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Common;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Notes.Mappers;
using Talim.Erp.Srm.Application.Features.Notes.Queries.ListNotes;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Notes;

public sealed class ListNotesEndpoint(IMediator mediator, ICurrentUserPermissions permissions)
    : EndpointWithoutRequest<Results<Ok<PagedResponse<NoteResponse>>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;
    private readonly ICurrentUserPermissions _permissions = permissions;

    public override void Configure()
    {
        Get(NoteApiRoutes.List);
        Policies(PermissionPolicy.For(SrmPermissions.Notes.Read));
        Tags("Notes");
        Summary(s => s.Summary =
            "Lists notes (paged, newest first), filtered by search, author, owner, tags and written date. Each row is the whole note — there is no single-note read. "
            + "The id filters widen (notes of any of them); tagIds narrows (notes carrying every one).");
    }

    public override async Task<Results<Ok<PagedResponse<NoteResponse>>, ValidationProblem, ProblemHttpResult>>
        ExecuteAsync(CancellationToken ct)
    {
        // Dates, not instants — whole UTC days, per `list-date-windows`. Bound explicitly because the
        // framework binder maps an unparseable value to null, which for a filter drops the bound entirely.
        var dates = new DateOnlyQueryBinder(HttpContext);
        var createdFrom = dates.Bind("createdFrom");
        var createdTo = dates.Bind("createdTo");
        if (dates.HasErrors)
        {
            return dates.ToValidationProblem();
        }

        var query = new ListNotesQuery(
            Query<int?>("pageNumber", isRequired: false) ?? 1,
            Query<int?>("pageSize", isRequired: false) ?? 20,
            Query<string?>("search", isRequired: false),
            Ids("authorUserIds"),
            Ids("partnerIds"), Ids("campaignIds"), Ids("projectIds"), Ids("contactIds"), Ids("taskIds"),
            createdFrom,
            createdTo,
            Ids("tagIds"),
            // Attachments only for a caller who may see documents; anyone else reads the note without them.
            await _permissions.HasPermissionAsync(SrmPermissions.Documents.Read, ct)
                || await _permissions.HasPermissionAsync(SrmPermissions.Documents.Manage, ct));

        var result = await _mediator.Send(query, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(new PagedResponse<NoteResponse>(
                result.Value.Items.Select(NoteMappers.ToResponse).ToList(),
                result.Value.PageNumber, result.Value.PageSize, result.Value.TotalCount, result.Value.TotalPages)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }

    private IReadOnlyList<Guid>? Ids(string name) => Query<IEnumerable<Guid>>(name, isRequired: false)?.ToList();
}
