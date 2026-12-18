using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Domain.Partners.Enums;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.ChangePartnerStatus;

/// <summary>
/// Loads the partner, maps the target <c>PartnerStatus</c> to the matching
/// aggregate transition, and persists. The validator guarantees a known status
/// name; the aggregate's guards enforce transition legality (an illegal move
/// throws a business-rule violation mapped to a 400 by the pipeline).
/// </summary>
public sealed class ChangePartnerStatusCommandHandler(IPartnerRepository repository,
    IContactRepository contacts, IPartnerCatalogueNameResolver names, TimeProvider timeProvider)
    : IRequestHandler<ChangePartnerStatusCommand, Result<PartnerDto>>
{
    private readonly IPartnerRepository _repository = repository;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async ValueTask<Result<PartnerDto>> Handle(
        ChangePartnerStatusCommand request, CancellationToken cancellationToken)
    {
        var partner = await _repository.GetWithReferencesAsync(request.Id, cancellationToken);
        if (partner is null)
        {
            return Result<PartnerDto>.NotFound();
        }

        var target = SmartEnum<PartnerStatus>.FromName(request.Status, ignoreCase: true);

        // The domain reads no clock; each transition raises an event carrying this timestamp.
        var nowUtc = _timeProvider.GetUtcNow();

        // Route the target status to the aggregate's guarded transition. Reaching
        // Active is `Restore` from Archived, `Activate` otherwise; Draft is not a
        // reachable target (a partner never returns to Draft).
        if (target == PartnerStatus.Active)
        {
            if (partner.Status == PartnerStatus.Archived)
            {
                partner.Restore(nowUtc);
            }
            else
            {
                partner.Activate(nowUtc);
            }
        }
        else if (target == PartnerStatus.Suspended)
        {
            partner.Suspend(nowUtc);
        }
        else if (target == PartnerStatus.Archived)
        {
            partner.Archive(nowUtc);
        }
        else
        {
            return Result<PartnerDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.Status),
                ErrorMessage = $"Cannot transition a partner to {target.Name}.",
            });
        }

        await _repository.UpdateAsync(partner, cancellationToken);

        // A status change writes no contact, so the marker's database state is current.
        var primaryContact = await contacts.GetPrimaryForPartnerAsync(partner.Id, cancellationToken);
        var catalogueNames = await names.ResolveAsync(partner, primaryContact, cancellationToken);

        return Result<PartnerDto>.Success(PartnerMappers.ToDto(partner, catalogueNames));
    }
}
