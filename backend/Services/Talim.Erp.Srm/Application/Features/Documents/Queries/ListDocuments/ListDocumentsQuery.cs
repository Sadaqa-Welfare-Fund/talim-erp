using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Documents.Queries.ListDocuments;

/// <summary>The only metadata read a document has. It returns the document whole, so the filters carry the
/// weight a single-read endpoint would otherwise take. The content is a separate endpoint — bytes are not a
/// JSON field.</summary>
public sealed record ListDocumentsQuery(
    int PageNumber = 1,
    int PageSize = 20,
    string? Search = null,
    IReadOnlyList<Guid>? DocumentTypeIds = null,
    IReadOnlyList<Guid>? UploadedByUserIds = null,
    IReadOnlyList<Guid>? PartnerIds = null,
    IReadOnlyList<Guid>? CampaignIds = null,
    IReadOnlyList<Guid>? ProjectIds = null,
    IReadOnlyList<Guid>? ContactIds = null,
    IReadOnlyList<Guid>? TaskIds = null,
    DateOnly? CreatedFrom = null,
    DateOnly? CreatedTo = null,
    IReadOnlyList<Guid>? TagIds = null,
    bool IncludeNotes = false) : IRequest<Result<PaginationResult<DocumentDto>>>;
