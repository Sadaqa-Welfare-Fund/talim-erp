using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Notes.Queries.ListNotes;

/// <summary>The only read a note has. It returns the note whole, so the filters carry the weight a single-read
/// endpoint would otherwise take. The owner and author filters widen (OR within each); <c>TagIds</c> narrows
/// (AND): a note carries many tags, so each one named must be carried. <c>IncludeDocuments</c> is not a filter: it
/// is the caller's document permission, set by the endpoint, and decides whether attachments are resolved.</summary>
public sealed record ListNotesQuery(
    int PageNumber = 1,
    int PageSize = 20,
    string? Search = null,
    IReadOnlyList<Guid>? AuthorUserIds = null,
    IReadOnlyList<Guid>? PartnerIds = null,
    IReadOnlyList<Guid>? CampaignIds = null,
    IReadOnlyList<Guid>? ProjectIds = null,
    IReadOnlyList<Guid>? ContactIds = null,
    IReadOnlyList<Guid>? TaskIds = null,
    DateOnly? CreatedFrom = null,
    DateOnly? CreatedTo = null,
    IReadOnlyList<Guid>? TagIds = null,
    bool IncludeDocuments = false) : IRequest<Result<PaginationResult<NoteDto>>>;
