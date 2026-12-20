using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Common;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Documents.Mappers;
using Talim.Erp.Srm.Application.Features.Documents.Queries.ListDocuments;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Documents;

public sealed class ListDocumentsEndpoint(IMediator mediator, ICurrentUserPermissions permissions)
    : EndpointWithoutRequest<Results<Ok<PagedResponse<DocumentResponse>>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;
    private readonly ICurrentUserPermissions _permissions = permissions;

    public override void Configure()
    {
        Get(DocumentApiRoutes.List);
        Policies(PermissionPolicy.For(SrmPermissions.Documents.Read));
        Tags("Documents");
        Summary(s => s.Summary =
            "Lists documents (paged, newest first), filtered by search, type, owner, uploader, tags and upload date. Each row is the whole document — the content has its own endpoint. "
            + "The id filters widen (documents of any of them); tagIds narrows (documents carrying every one).");
    }

    public override async Task<Results<Ok<PagedResponse<DocumentResponse>>, ValidationProblem, ProblemHttpResult>>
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

        var query = new ListDocumentsQuery(
            Query<int?>("pageNumber", isRequired: false) ?? 1,
            Query<int?>("pageSize", isRequired: false) ?? 20,
            Query<string?>("search", isRequired: false),
            Ids("documentTypeIds"),
            Ids("uploadedByUserIds"),
            Ids("partnerIds"), Ids("campaignIds"), Ids("projectIds"), Ids("contactIds"), Ids("taskIds"),
            createdFrom,
            createdTo,
            Ids("tagIds"),
            // The notes each document is on, only for a caller who may read notes.
            await _permissions.HasPermissionAsync(SrmPermissions.Notes.Read, ct));

        var result = await _mediator.Send(query, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(new PagedResponse<DocumentResponse>(
                result.Value.Items.Select(DocumentMappers.ToResponse).ToList(),
                result.Value.PageNumber, result.Value.PageSize, result.Value.TotalCount, result.Value.TotalPages)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }

    private IReadOnlyList<Guid>? Ids(string name) => Query<IEnumerable<Guid>>(name, isRequired: false)?.ToList();
}
