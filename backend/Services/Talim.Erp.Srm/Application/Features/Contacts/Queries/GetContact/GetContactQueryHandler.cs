using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;

namespace Talim.Erp.Srm.Application.Features.Contacts.Queries.GetContact;

public sealed class GetContactQueryHandler(
    IContactRepository repository, IContactCatalogueNameResolver names)
    : IRequestHandler<GetContactQuery, Result<ContactDto>>
{
    private readonly IContactRepository _repository = repository;
    private readonly IContactCatalogueNameResolver _names = names;

    public async ValueTask<Result<ContactDto>> Handle(GetContactQuery request, CancellationToken cancellationToken)
    {
        // GetWithReferencesAsync, never GetByIdAsync: the latter resolves to FindAsync and would return the
        // contact with its languages empty — indistinguishable, to the caller, from a contact that references none.
        var contact = await _repository.GetWithReferencesAsync(request.Id, cancellationToken);

        if (contact is null)
        {
            return Result<ContactDto>.NotFound();
        }

        var names = await _names.ResolveAsync(contact, cancellationToken);
        return Result<ContactDto>.Success(ContactMappers.ToDto(contact, names));
    }
}
