using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.SignPartnerMou;

public sealed class SignPartnerMouCommandHandler(
    IPartnerRepository repository, IContactRepository contacts, TimeProvider timeProvider,
    ICurrentUserContext currentUser, IPartnerCatalogueNameResolver names)
    : IRequestHandler<SignPartnerMouCommand, Result<PartnerDto>>
{
    private readonly IPartnerRepository _repository = repository;
    private readonly IContactRepository _contacts = contacts;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ICurrentUserContext _currentUser = currentUser;
    private readonly IPartnerCatalogueNameResolver _names = names;

    public async ValueTask<Result<PartnerDto>> Handle(SignPartnerMouCommand request, CancellationToken cancellationToken)
    {
        var partner = await _repository.GetWithReferencesAsync(request.Id, cancellationToken);
        if (partner is null)
        {
            return Result<PartnerDto>.NotFound();
        }

        partner.SignMou(_timeProvider.GetUtcNow(), _currentUser.LocalUserId);

        await _repository.UpdateAsync(partner, cancellationToken);

        // Signing an MoU writes no contact, so the marker's database state is current.
        var primaryContact = await _contacts.GetPrimaryForPartnerAsync(partner.Id, cancellationToken);
        var names = await _names.ResolveAsync(partner, primaryContact, cancellationToken);

        return Result<PartnerDto>.Success(PartnerMappers.ToDto(partner, names));
    }
}
