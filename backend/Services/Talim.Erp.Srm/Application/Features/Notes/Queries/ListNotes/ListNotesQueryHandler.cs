using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Notes.Mappers;
using Talim.Erp.Srm.Domain.Notes.Specifications;

namespace Talim.Erp.Srm.Application.Features.Notes.Queries.ListNotes;

public sealed class ListNotesQueryHandler(
    INoteRepository repository, INoteReferenceNameResolver names)
    : IRequestHandler<ListNotesQuery, Result<PaginationResult<NoteDto>>>
{
    public async ValueTask<Result<PaginationResult<NoteDto>>> Handle(ListNotesQuery request, CancellationToken ct)
    {
        // One specification, two evaluations: the page and the count. Ardalis evaluates criteria-only for the
        // count, so the total reflects the filter without the paging — and cannot describe a different query
        // than the rows.
        var spec = new NotesListSpecification(
            request.Search, request.AuthorUserIds,
            request.PartnerIds, request.CampaignIds, request.ProjectIds, request.ContactIds, request.TaskIds,
            request.CreatedFrom, request.CreatedTo,
            request.PageNumber, request.PageSize, request.TagIds);

        var notes = await repository.ListAsync(spec, ct);
        var total = await repository.CountAsync(spec, ct);
        var referenceNames = await names.ResolveForListAsync(notes, request.IncludeDocuments, ct);

        IReadOnlyCollection<NoteDto> items =
            notes.Select(n => NoteMappers.ToDto(n, referenceNames)).ToList();

        return Result<PaginationResult<NoteDto>>.Success(
            new PaginationResult<NoteDto>(items, total, request.PageNumber, request.PageSize));
    }
}
