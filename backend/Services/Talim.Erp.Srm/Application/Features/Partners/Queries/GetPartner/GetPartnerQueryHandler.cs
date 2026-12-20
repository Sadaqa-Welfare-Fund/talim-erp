using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;

namespace Talim.Erp.Srm.Application.Features.Partners.Queries.GetPartner;

public sealed class GetPartnerQueryHandler(
    IPartnerRepository repository, IContactRepository contacts, IPartnerCatalogueNameResolver names)
    : IRequestHandler<GetPartnerQuery, Result<PartnerDto>>
{
    private readonly IPartnerRepository _repository = repository;
    private readonly IPartnerCatalogueNameResolver _names = names;

    public async ValueTask<Result<PartnerDto>> Handle(GetPartnerQuery request, CancellationToken cancellationToken)
    {
        var partner = await _repository.GetWithReferencesAsync(request.Id, cancellationToken);

        if (partner is null)
        {
            return Result<PartnerDto>.NotFound();
        }

        // The read path is the one place the primary-contact query still belongs: nothing here has staged a
        // change to the marker, so the database is the truth.
        var primaryContact = await contacts.GetPrimaryForPartnerAsync(partner.Id, cancellationToken);
        var names = await _names.ResolveAsync(partner, primaryContact, cancellationToken);
        return Result<PartnerDto>.Success(PartnerMappers.ToDto(partner, names));
    }
}
