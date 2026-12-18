using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Documents.Queries.DownloadDocument;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Documents;

/// <summary>
/// Authenticated read-through for private blob content. The storage container has no public access, so a
/// browser never touches blob storage directly — it requests this endpoint through the BFF proxy, which
/// attaches the bearer token, and the API streams the bytes using its own credentials.
/// <para>
/// Addressed by the document's own id. The storage key is resolved server-side and appears in no route, so
/// there is no client-supplied path to parse and therefore no traversal surface to defend — the property that
/// routing by path would have cost, and that the BFF proxy would then have had to defend a second time.
/// </para>
/// <para>
/// Gated on its own rather than trusting the proxy hop: the gateway is publicly reachable, so the endpoint has
/// to authorize the caller itself.
/// </para>
/// </summary>
public sealed class DownloadDocumentEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<FileStreamHttpResult, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(DocumentApiRoutes.Content);
        Policies(PermissionPolicy.For(SrmPermissions.Documents.Read));
        Tags("Documents");
        Summary(s => s.Summary = "Downloads a document's content, always as an attachment.");
    }

    public override async Task<Results<FileStreamHttpResult, ProblemHttpResult>> ExecuteAsync(CancellationToken ct)
    {
        var result = await _mediator.Send(new DownloadDocumentQuery(Route<Guid>("id")), ct);

        if (result.Status is not ResultStatus.Ok)
        {
            return result.Status switch
            {
                ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
                _ => result.ToProblem(),
            };
        }

        // The headers and the streaming result are built in one place, testable without an HTTP host — see
        // DocumentContentResponseWriter for what each one is for.
        return DocumentContentResponseWriter.Write(HttpContext.Response, result.Value);
    }
}
