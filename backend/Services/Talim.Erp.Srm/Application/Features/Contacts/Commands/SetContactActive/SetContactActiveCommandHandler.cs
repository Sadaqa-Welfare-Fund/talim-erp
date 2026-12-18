using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;

namespace Talim.Erp.Srm.Application.Features.Contacts.Commands.SetContactActive;

/// <summary>
/// Loads the contact, routes <c>IsActive</c> to the aggregate's <c>Activate</c>/<c>Deactivate</c>, and persists.
/// Both transitions are idempotent, so there is no illegal move to reject. The response carries the whole
/// contact with its references — the SRM write convention — so the reference-loading read is used even though
/// this mutation touches none.
/// </summary>
public sealed class SetContactActiveCommandHandler(
    IContactRepository repository, IContactCatalogueNameResolver names, TimeProvider timeProvider)
    : IRequestHandler<SetContactActiveCommand, Result<ContactDto>>
{
    private readonly IContactRepository _repository = repository;

    public async ValueTask<Result<ContactDto>> Handle(
        SetContactActiveCommand request, CancellationToken cancellationToken)
    {
        var contact = await _repository.GetWithReferencesAsync(request.Id, cancellationToken);
        if (contact is null)
        {
            return Result<ContactDto>.NotFound();
        }

        if (request.IsActive)
        {
            contact.Activate(timeProvider.GetUtcNow());
        }
        else
        {
            contact.Deactivate(timeProvider.GetUtcNow());
        }

        await _repository.UpdateAsync(contact, cancellationToken);

        var catalogueNames = await names.ResolveAsync(contact, cancellationToken);

        return Result<ContactDto>.Success(ContactMappers.ToDto(contact, catalogueNames));
    }
}
