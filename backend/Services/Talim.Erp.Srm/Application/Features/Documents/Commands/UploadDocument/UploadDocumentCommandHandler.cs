using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Storage;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Documents.Mappers;
using Talim.Erp.Srm.Domain.Documents.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Documents.Commands.UploadDocument;

/// <summary>
/// Verifies every reference the payload names, determines what the file actually is, stores the bytes, then
/// writes the document. Each reference check is a question owned by another aggregate and asked through that
/// aggregate's bespoke repository; the uploader is asked through the cross-module <see cref="IUserDirectory"/>
/// seam, because it names a user in Identity rather than a row this module can reach. The validator has already
/// ruled on shape, on size and on the exactly-one-owner rule — everything here needs a query or the bytes
/// themselves, which is what keeps it out of the validator.
/// <para>
/// <strong>Order matters.</strong> References and content are checked before anything durable happens, so the
/// common failures never leave bytes behind. Storage is the first irreversible step, and the only one this
/// handler has to compensate for.
/// </para>
/// </summary>
public sealed class UploadDocumentCommandHandler(
    IDocumentRepository repository,
    IFileStorageService storage,
    IUserDirectory users,
    IDocumentTypeRepository documentTypes,
    IPartnerRepository partners,
    ICampaignRepository campaigns,
    IProjectRepository projects,
    IContactRepository contacts,
    ITaskRepository tasks,
    IDocumentReferenceNameResolver names,
    ITagRepository tags) : IRequestHandler<UploadDocumentCommand, Result<DocumentDto>>
{
    public async ValueTask<Result<DocumentDto>> Handle(UploadDocumentCommand request, CancellationToken ct)
    {
        if (!await users.IsActiveUserAsync(request.UploadedByUserId!.Value, ct))
        {
            return Invalid(nameof(request.UploadedByUserId), "The uploading user does not name an active user.");
        }

        if (!await documentTypes.ExistsAsync(request.DocumentTypeId!.Value, ct))
        {
            return Invalid(nameof(request.DocumentTypeId), "The document type id does not exist.");
        }

        var ownerError = await VerifyOwnerAsync(request, ct);
        if (ownerError is not null)
        {
            return ownerError;
        }

        // Before the bytes are stored, like every other reference: a refused tag must leave nothing behind. A new
        // document holds nothing, so a retired tag is refused (rule A).
        if (await TagAssignment.VerifyAsync(tags, request.TagIds, held: [], ct) is { } tagError)
        {
            return Result<DocumentDto>.Invalid(tagError);
        }

        // The client's declared content type never reaches this method — the command does not carry one. What
        // gets stored and later served back is read out of the bytes, because the multipart header is
        // attacker-controlled and a file stored under a type it does not have is a file served under one too.
        if (!DocumentFileTypeSniffer.TrySniff(request.Content, request.OriginalFileName, out var contentType))
        {
            return Invalid(
                nameof(request.Content),
                "The file type is not recognised or not supported. Accepted: PDF, PNG, JPEG, DOCX, XLSX, CSV.");
        }

        // First irreversible step. Everything above could fail without consequence; from here a failure has
        // bytes to account for.
        var storageKey = await storage.UploadAsync(request.Content, contentType, ct);

        Document document;
        try
        {
            document = Document.Create(
                request.Title,
                request.DocumentTypeId!.Value,
                storageKey,
                request.OriginalFileName,
                contentType,
                request.SizeBytes,
                request.UploadedByUserId!.Value,
                request.Description,
                request.PartnerId, request.CampaignId, request.ProjectId, request.ContactId, request.TaskId,
                request.TagIds);

            await repository.AddAsync(document, ct);
        }
        catch
        {
            // The bytes are already durable but no row will ever reference them — delete them rather than leak,
            // then rethrow so the ambient transaction still rolls back and the caller still sees the failure.
            //
            // What this CANNOT reach, and it is worth stating rather than discovering: the commit itself.
            // EfRepository.SaveChangesAsync only stages; TransactionBehavior flushes and commits after this
            // handler returns, outside any catch written here. A commit that fails after a successful upload
            // therefore leaves an orphaned blob. That residue is accepted — it costs storage, not correctness —
            // and the storage layer's upload log is what makes it investigable. Closing it would need an
            // outbox or a saga; the mirror-image case on delete IS closed, through IPostCommitActions.
            await storage.DeleteAsync(storageKey, CancellationToken.None);
            throw;
        }

        var referenceNames = await names.ResolveAsync(document, includeNotes: false, ct);
        return Result<DocumentDto>.Success(DocumentMappers.ToDto(document, referenceNames));
    }

    /// <summary>Exactly one owner is set — the validator guarantees it — so exactly one of these runs.</summary>
    private async Task<Result<DocumentDto>?> VerifyOwnerAsync(UploadDocumentCommand request, CancellationToken ct)
    {
        if (request.PartnerId is { } partnerId && !await partners.ExistsAsync(partnerId, ct))
        {
            return Invalid(nameof(request.PartnerId), "The partner id does not exist.");
        }

        if (request.CampaignId is { } campaignId && (await campaigns.ListByIdsAsync([campaignId], ct)).Count == 0)
        {
            return Invalid(nameof(request.CampaignId), "The campaign id does not exist.");
        }

        if (request.ProjectId is { } projectId && (await projects.ListByIdsAsync([projectId], ct)).Count == 0)
        {
            return Invalid(nameof(request.ProjectId), "The project id does not exist.");
        }

        if (request.ContactId is { } contactId && (await contacts.ListByIdsAsync([contactId], ct)).Count == 0)
        {
            return Invalid(nameof(request.ContactId), "The contact id does not exist.");
        }

        if (request.TaskId is { } taskId && (await tasks.ListByIdsAsync([taskId], ct)).Count == 0)
        {
            return Invalid(nameof(request.TaskId), "The task id does not exist.");
        }

        return null;
    }

    private static Result<DocumentDto> Invalid(string identifier, string message) =>
        Result<DocumentDto>.Invalid(new ValidationError { Identifier = identifier, ErrorMessage = message });
}
