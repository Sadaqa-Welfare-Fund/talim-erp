using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.SetPartnerPrimaryContact;

/// <summary>
/// Loads the partner and, when a contact is supplied, enforces ownership before choosing it as primary: an
/// unlinked contact is adopted (linked to this partner in the same transaction), a contact already on this partner
/// is used as-is, and a contact of another partner (or a missing one) is rejected.
/// <para>
/// The marker lives on the contact, so this writes contacts and never the partner — the partner is loaded for the
/// 404 and for the response. Setting a new primary clears the incumbent; naming the contact that already holds
/// the marker returns early, because clearing and re-marking it would raise two events and append two log rows
/// for a request that changed nothing.
/// </para>
/// </summary>
public sealed class SetPartnerPrimaryContactCommandHandler(
    IPartnerRepository partners, IContactRepository contacts,
    TimeProvider timeProvider, IPartnerCatalogueNameResolver names)
    : IRequestHandler<SetPartnerPrimaryContactCommand, Result<PartnerDto>>
{
    public async ValueTask<Result<PartnerDto>> Handle(SetPartnerPrimaryContactCommand request, CancellationToken ct)
    {
        var partner = await partners.GetWithReferencesAsync(request.PartnerId, ct);
        if (partner is null)
        {
            return Result<PartnerDto>.NotFound();
        }

        var nowUtc = timeProvider.GetUtcNow();
        var incumbent = await contacts.GetPrimaryForPartnerAsync(partner.Id, ct);

        // The contact this request leaves as primary — handed to the resolver rather than looked up, because the
        // marker's write is staged and a query would read the database's pre-command state. Null when the
        // request clears it. The no-op branch sets it to the incumbent; set overwrites it below.
        ContactAggregate? resultingPrimary = null;

        if (request.ContactId is { } contactId)
        {
            // The no-op, checked before anything is cleared: the spec requires a request naming the current
            // primary to change nothing and log nothing. The resulting primary is the incumbent, unchanged.
            if (incumbent?.Id == contactId)
            {
                return Result<PartnerDto>.Success(
                    PartnerMappers.ToDto(partner, await names.ResolveAsync(partner, incumbent, ct)));
            }

            var contact = await contacts.GetByIdAsync(contactId, ct);
            if (contact is null)
            {
                return Invalid(nameof(request.ContactId), "The contact id does not exist.");
            }

            if (contact.PartnerId is null)
            {
                // Adopt: an unlinked contact is linked to this partner in the same transaction.
                contact.LinkToPartner(partner.Id, nowUtc);
            }
            else if (contact.PartnerId != partner.Id)
            {
                return Invalid(nameof(request.ContactId), "The contact belongs to another partner.");
            }

            if (incumbent is not null)
            {
                // Superseded, not merely cleared: this half of the handover writes the incumbent's own log row but
                // leaves the partner's to the mark below, so the switch appends one PrimaryContactChanged row
                // naming the new contact. Both rows would carry the same nowUtc, so a reader could not order them
                // to tell which one is current.
                incumbent.ClearPrimaryMarker(nowUtc, supersededBy: contact.Id);
                await contacts.UpdateAsync(incumbent, ct);
            }

            contact.MarkPrimaryFor(partner.Id, nowUtc);
            await contacts.UpdateAsync(contact, ct);
            resultingPrimary = contact;
        }
        else if (incumbent is not null)
        {
            incumbent.ClearPrimaryMarker(nowUtc);
            await contacts.UpdateAsync(incumbent, ct);
            // resultingPrimary stays null: the request cleared the marker.
        }

        var catalogueNames = await names.ResolveAsync(partner, resultingPrimary, ct);
        return Result<PartnerDto>.Success(PartnerMappers.ToDto(partner, catalogueNames));
    }

    private static Result<PartnerDto> Invalid(string id, string msg) =>
        Result<PartnerDto>.Invalid(new ValidationError { Identifier = id, ErrorMessage = msg });
}
