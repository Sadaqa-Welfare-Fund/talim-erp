using FluentValidation;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Domain.Documents.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Documents.Commands.UploadDocument;

/// <summary>
/// Stateless rules only: the title's bounds, the description's, the required references being present, and the
/// exactly-one-owner count. Whether any of those ids names a real row is a database question and lives in the
/// handler; whether the bytes are an acceptable file is a sniffing question and lives there too.
/// <para>
/// The owner rule is stated here <em>and</em> in the aggregate on purpose. The aggregate's guard is what makes
/// it unbypassable; this is what turns it into a 400 with a readable message instead of a business-rule
/// exception. So these cases and <c>DocumentTests</c>' assert the same rule at two levels, and a partial edit
/// fails one of them.
/// </para>
/// </summary>
public sealed class UploadDocumentCommandValidator : AbstractValidator<UploadDocumentCommand>
{
    /// <summary>
    /// Bounds the uploaded file. Matches the gateway's own ceiling rather than inventing a second number:
    /// <c>RequestValidationMiddleware</c> already caps every request at 10 MB on the body stream itself, so a
    /// larger bound here would be unreachable and a smaller one would reject at two different sizes depending
    /// on which limit was hit first. The multipart envelope means the usable file size is somewhat under this.
    /// </summary>
    public const long MaxSizeBytes = 10 * 1024 * 1024;

    public UploadDocumentCommandValidator()
    {
        RuleFor(c => c.Title).NotEmpty().MaximumLength(Document.MaxTitleLength);
        RuleFor(c => c.TagIds).Must(TagAssignment.WithinCap).WithMessage(TagAssignment.TooManyTagsMessage);
        RuleFor(c => c.Description).MaximumLength(Document.MaxDescriptionLength);
        RuleFor(c => c.OriginalFileName).NotEmpty().MaximumLength(Document.MaxOriginalFileNameLength);

        RuleFor(c => c.DocumentTypeId).Must(id => id is { } v && v != Guid.Empty)
            .WithMessage("Document type is required.");

        // Not a payload field — the endpoint reads it from the authenticated request. Null here means the
        // caller could not be resolved to a local user, which is a failure worth naming rather than a document
        // filed under nobody.
        RuleFor(c => c.UploadedByUserId).Must(id => id is { } v && v != Guid.Empty)
            .WithMessage("The uploading user could not be resolved.");

        RuleFor(c => c.SizeBytes)
            .GreaterThan(0).WithMessage("The file is empty.")
            .LessThanOrEqualTo(MaxSizeBytes)
            .WithMessage($"The file exceeds the maximum upload size of {MaxSizeBytes / (1024 * 1024)}MB.");

        RuleFor(c => c)
            .Must(c => OwnerCount(c) == 1)
            .WithName(nameof(UploadDocumentCommand.PartnerId))
            .WithMessage("A document must reference exactly one of partner, campaign, project, contact or task.");
    }

    private static int OwnerCount(UploadDocumentCommand c) =>
        new[] { c.PartnerId, c.CampaignId, c.ProjectId, c.ContactId, c.TaskId }
            .Count(id => id is { } v && v != Guid.Empty);
}
