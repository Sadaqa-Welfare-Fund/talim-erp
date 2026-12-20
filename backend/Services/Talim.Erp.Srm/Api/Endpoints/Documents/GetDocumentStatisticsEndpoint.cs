using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Documents.Mappers;
using Talim.Erp.Srm.Application.Features.Documents.Queries.GetDocumentStatistics;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Documents;

public sealed class GetDocumentStatisticsEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<DocumentStatisticsResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(DocumentApiRoutes.Statistics);
        Policies(PermissionPolicy.For(SrmPermissions.Documents.Read));
        Tags("Documents");
        Summary(s => s.Summary =
            "Document counts across the library: the total, the summed size in bytes, and three partitions "
            + "(document type, content type, and the kind of thing the document is attached to). Every byX "
            + "partition sums to the total; there is no tally. `totalSizeBytes` covers only the documents a read "
            + "can see — a deleted document still occupies storage, and this describes the browsable library, "
            + "not the bill. `deleted` counts documents no read can see: it is NOT part of `total`, appears in no "
            + "partition, and adds nothing to the size sum. Content types are reported as stored, the MIME string "
            + "serving as both id and name. Takes no parameters; filters and paging sent anyway are ignored.");
    }

    public override async Task<Results<Ok<DocumentStatisticsResponse>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var result = await _mediator.Send(new GetDocumentStatisticsQuery(), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(DocumentMappers.ToStatisticsResponse(result.Value)),
            _ => result.ToProblem(),
        };
    }
}
