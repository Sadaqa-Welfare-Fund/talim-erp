using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Documents.Mappers;
using Talim.Erp.Srm.Domain.Documents.Specifications;

namespace Talim.Erp.Srm.Application.Features.Documents.Queries.ListDocuments;

public sealed class ListDocumentsQueryHandler(
    IDocumentRepository repository, IDocumentReferenceNameResolver names)
    : IRequestHandler<ListDocumentsQuery, Result<PaginationResult<DocumentDto>>>
{
    public async ValueTask<Result<PaginationResult<DocumentDto>>> Handle(
        ListDocumentsQuery request,
        CancellationToken ct)
    {
        // One specification, two evaluations: the page and the count. Ardalis evaluates criteria-only for the
        // count, so the total reflects the filter without the paging — and cannot describe a different query
        // than the rows.
        var spec = new DocumentsListSpecification(
            request.Search, request.DocumentTypeIds, request.UploadedByUserIds,
            request.PartnerIds, request.CampaignIds, request.ProjectIds, request.ContactIds, request.TaskIds,
            request.CreatedFrom, request.CreatedTo,
            request.PageNumber, request.PageSize,
            request.TagIds);

        var documents = await repository.ListAsync(spec, ct);
        var total = await repository.CountAsync(spec, ct);
        var referenceNames = await names.ResolveForListAsync(documents, request.IncludeNotes, ct);

        IReadOnlyCollection<DocumentDto> items =
            documents.Select(d => DocumentMappers.ToDto(d, referenceNames)).ToList();

        return Result<PaginationResult<DocumentDto>>.Success(
            new PaginationResult<DocumentDto>(items, total, request.PageNumber, request.PageSize));
    }
}
