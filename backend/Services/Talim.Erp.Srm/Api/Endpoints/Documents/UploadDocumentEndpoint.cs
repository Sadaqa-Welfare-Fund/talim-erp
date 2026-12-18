using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Features.Documents.Commands.UploadDocument;
using Talim.Erp.Srm.Application.Features.Documents.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Documents;

public sealed class UploadDocumentEndpoint(IMediator mediator, ICurrentUserContext currentUser)
    : Endpoint<UploadDocumentRequest, Results<Created<DocumentResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;
    private readonly ICurrentUserContext _currentUser = currentUser;

    public override void Configure()
    {
        Post(DocumentApiRoutes.Create);
        Policies(PermissionPolicy.For(SrmPermissions.Documents.Manage));
        Tags("Documents");
        AllowFileUploads();
        // Matches the gateway's own ceiling rather than inventing a second number: RequestValidationMiddleware
        // already caps every request at 10 MB on the body stream itself. Declaring it here too means the
        // rejection is attributable to this endpoint rather than to a middleware the caller never sees.
        MaxRequestBodySize(UploadDocumentCommandValidator.MaxSizeBytes);
        Summary(s => s.Summary = "Uploads one document, filed against exactly one owner.");
    }

    public override async Task<Results<Created<DocumentResponse>, ValidationProblem, ProblemHttpResult>>
        ExecuteAsync(UploadDocumentRequest req, CancellationToken ct)
    {
        if (req.File is null || req.File.Length == 0)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(UploadDocumentRequest.File)] = ["A file is required."],
            });
        }

        // Copy the upload into a stream this request owns, BEFORE the handler sees it.
        //
        // Not an optimisation, and not a multi-file concern despite reading like one. ASP.NET Core hands over a
        // ReferenceReadStream over the request's shared buffer state; the handler sniffs the leading bytes to
        // decide the content type, then storage rewinds to 0 to upload — and seeking that stream after reading
        // it throws "inner stream position has changed unexpectedly". Sniffing is what makes this bite with a
        // single file. An owned MemoryStream is seekable and independently positioned, which is what both steps
        // need.
        await using var buffer = new MemoryStream();
        await req.File.CopyToAsync(buffer, ct);
        buffer.Position = 0;

        // The uploader is read from the authenticated request, never from the payload — a client that could name
        // the uploader could file a document in somebody else's name, and the list filters by it. Null here
        // means the caller has no mirrored local user yet; the validator turns that into a readable 400 rather
        // than a document filed under nobody.
        var command = new UploadDocumentCommand(
            buffer,
            req.File.FileName,
            req.File.Length,
            req.Title,
            req.DocumentTypeId,
            _currentUser.LocalUserId,
            req.Description,
            req.PartnerId, req.CampaignId, req.ProjectId, req.ContactId, req.TaskId,
            req.TagIds);

        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            // The location is the collection, not the resource: there is no GET /{id} for the metadata, and a
            // Location header naming a route that 404s would be worse than one naming the list the document is
            // now in. The content has its own route, but it is a sub-resource rather than the thing created.
            ResultStatus.Ok => TypedResults.Created(
                DocumentApiRoutes.List, DocumentMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}

/// <summary>
/// Colocated with the endpoint rather than living in ApiContracts because <see cref="IFormFile"/> needs an
/// ASP.NET Core reference the shared contracts project does not have.
/// </summary>
public sealed class UploadDocumentRequest
{
    public IFormFile? File { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public Guid? DocumentTypeId { get; set; }

    public Guid? PartnerId { get; set; }

    public Guid? CampaignId { get; set; }

    public Guid? ProjectId { get; set; }

    public Guid? ContactId { get; set; }

    public Guid? TaskId { get; set; }

    /// <summary>Repeated <c>tagIds</c> form fields. At most 50; each must exist and be active.</summary>
    public List<Guid>? TagIds { get; set; }
}
