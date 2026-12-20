using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Domain.Contacts.Specifications;

namespace Talim.Erp.Srm.Application.Features.Contacts.Queries.ListContacts;

public sealed class ListContactsQueryHandler(
    IContactRepository repository, IContactCatalogueNameResolver names)
    : IRequestHandler<ListContactsQuery, Result<PaginationResult<ContactListItemDto>>>
{
    private readonly IContactRepository _repository = repository;
    private readonly IContactCatalogueNameResolver _names = names;

    public async ValueTask<Result<PaginationResult<ContactListItemDto>>> Handle(
        ListContactsQuery request, CancellationToken cancellationToken)
    {
        ContactType? contactTypeFilter = null;
        if (!string.IsNullOrWhiteSpace(request.ContactType)
            && !SmartEnum<ContactType>.TryFromName(request.ContactType, ignoreCase: true, out contactTypeFilter))
        {
            return Invalid(nameof(request.ContactType), $"'{request.ContactType}' is not a valid ContactType.");
        }

        // Catalogue ids are not resolved against their catalogues: an unknown id is a filter that matches
        // nothing, not a bad request. Empty ids are dropped by the spec.
        var spec = new ContactsListSpecification(
            request.Search,
            request.IsActive,
            contactTypeFilter,
            request.CountryIds,
            request.LanguageIds,
            request.PartnerId,
            request.PageNumber,
            request.PageSize,
            request.TagIds);

        var contacts = await _repository.ListAsync(spec, cancellationToken);

        // Same spec for the total: Ardalis CountAsync evaluates criteria-only (applies the Where filter,
        // ignores OrderBy/Skip/Take), so the count reflects the filter, not the page window.
        var totalCount = await _repository.CountAsync(spec, cancellationToken);

        // One lookup for the page — the countries in use. CountryId is a scalar column, so this joins no link
        // table and the list's SQL shape holds.
        var catalogueNames = await _names.ResolveForListAsync(contacts, cancellationToken);

        IReadOnlyCollection<ContactListItemDto> items = contacts
            .Select(c => ContactMappers.ToListItemDto(c, catalogueNames))
            .ToList();

        return Result<PaginationResult<ContactListItemDto>>.Success(
            new PaginationResult<ContactListItemDto>(items, totalCount, request.PageNumber, request.PageSize));
    }

    private static Result<PaginationResult<ContactListItemDto>> Invalid(string identifier, string message) =>
        Result<PaginationResult<ContactListItemDto>>.Invalid(
            new ValidationError { Identifier = identifier, ErrorMessage = message });
}
