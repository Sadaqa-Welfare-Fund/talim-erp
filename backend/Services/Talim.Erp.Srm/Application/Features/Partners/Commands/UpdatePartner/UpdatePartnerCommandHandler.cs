using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Domain.Partners.Specifications;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartner;

/// <summary>
/// Loads the partner, verifies the referenced catalogue ids exist, full-replaces its profile and persists.
/// NotFound on unknown id; Invalid on the first unknown catalogue reference. The assessment, the lifecycle
/// status and the governance acts are untouched — only the profile setters are called.
/// </summary>
public sealed class UpdatePartnerCommandHandler(
    IPartnerRepository repository,
    ICountryRepository countryRepository,
    ICityRepository cityRepository,
    IProgramAreaRepository programAreaRepository,
    IPartnerTypeRepository partnerTypeRepository,
    IContactRepository contactRepository,
    IPartnerCatalogueNameResolver names,
    IAggregateChangeProbe changes,
    TimeProvider timeProvider,
    ITagRepository tags)
    : IRequestHandler<UpdatePartnerCommand, Result<PartnerDto>>
{
    public async ValueTask<Result<PartnerDto>> Handle(UpdatePartnerCommand request, CancellationToken cancellationToken)
    {
        var partner = await repository.GetWithReferencesAsync(request.Id, cancellationToken);
        if (partner is null)
        {
            return Result<PartnerDto>.NotFound();
        }

        var invalid = await ValidateCatalogueReferencesAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return Result<PartnerDto>.Invalid(invalid);
        }

        // Held = what the partner carries now, which GetWithReferencesAsync loaded: a retired tag it already has
        // is kept, only a newly named one is refused.
        if (await TagAssignment.VerifyAsync(tags, request.TagIds, held: partner.TagIds, cancellationToken) is { } tagError)
        {
            return Result<PartnerDto>.Invalid(tagError);
        }

        // The same rule as create, and it has to live here too: the index cannot tell a rename from an insert,
        // so a check that existed only on create would leave the name unguarded from the first edit onward. The
        // self-exclusion is what keeps an ordinary save — one that does not rename the partner — from finding the
        // partner itself and calling it a duplicate.
        var duplicate = await repository.FirstOrDefaultAsync(
            new PartnerByNameSpecification(request.Name), cancellationToken);
        if (duplicate is not null && duplicate.Id != partner.Id)
        {
            return Result<PartnerDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = $"A partner named '{request.Name.Trim()}' already exists.",
            });
        }

        // Full replace: each setter takes the supplied value, so an omitted optional value clears its slice.
        partner.Rename(request.Name);
        partner.SetContactDetails(
            PartnerMappers.ToEmail(request.Email!),
            request.Phone is null ? null : PartnerMappers.ToPhone(request.Phone),
            string.IsNullOrWhiteSpace(request.AddressLine1)
                ? null
                : PartnerMappers.ToAddress(
                    request.AddressLine1, request.AddressLine2, request.AddressCityId,
                    request.AddressState, request.AddressPostalCode, request.AddressCountryId!.Value),
            request.Website);
        partner.SetPartnerType(request.PartnerTypeId!.Value);
        partner.SetCountries(request.CountryIds);
        partner.SetServedProgramAreas(request.ServedProgramAreaIds);
        partner.ReplaceBankAccounts(ToBankAccounts(request));
        partner.SetTags(request.TagIds);

        // After the setters, before the write is staged: a full replace calls every setter unconditionally, so
        // this is the first moment "what changed" exists anywhere. The probe answers in field names only —
        // nothing it returns could put an account number or an address into the activity log.
        partner.RecordProfileUpdated(
            timeProvider.GetUtcNow(), changes.ModifiedPropertyNames(partner));

        await repository.UpdateAsync(partner, cancellationToken);

        // This command writes no contact, so the database still holds the truth about the marker. The lookup
        // moved out of the resolver rather than being added: the query count is unchanged.
        var primaryContact = await contactRepository.GetPrimaryForPartnerAsync(partner.Id, cancellationToken);
        var catalogueNames = await names.ResolveAsync(partner, primaryContact, cancellationToken);

        return Result<PartnerDto>.Success(PartnerMappers.ToDto(partner, catalogueNames));
    }

    /// <summary>Verifies every referenced catalogue id exists, in the pinned order — partner type, countries,
    /// languages, program areas — reporting only the first catalogue that fails. Red flags are not this
    /// request's concern; they are assessment and travel through the compliance endpoint. Absent or empty ids
    /// are skipped — requiring them is the validator's job.</summary>
    private async Task<ValidationError?> ValidateCatalogueReferencesAsync(
        UpdatePartnerCommand request, CancellationToken cancellationToken)
    {
        if (request.PartnerTypeId is { } partnerTypeId && partnerTypeId != Guid.Empty
            && !await partnerTypeRepository.ExistsAsync(partnerTypeId, cancellationToken))
        {
            return Error(nameof(request.PartnerTypeId), "The partner type id does not exist.");
        }

        // A partner's operating countries and its address country both reference the Countries catalogue, so
        // they resolve in one lookup — which is why an unknown address country reports as CountryIds.
        var countryIds = NonEmpty(request.CountryIds);
        if (request.AddressCountryId is { } addressCountryId && addressCountryId != Guid.Empty)
        {
            countryIds.Add(addressCountryId);
        }

        if (!await countryRepository.AllExistAsync(countryIds, cancellationToken))
        {
            return Error(nameof(request.CountryIds), "One or more country ids do not exist.");
        }

        if (request.AddressCityId is { } addressCityId && addressCityId != Guid.Empty
            && request.AddressCountryId is { } addressCountry && addressCountry != Guid.Empty
            && !await cityRepository.ExistsInCountryAsync(addressCityId, addressCountry, cancellationToken))
        {
            return Error(nameof(request.AddressCityId),
                "The address city id does not name a city of the address country.");
        }


        if (!await programAreaRepository.AllExistAsync(NonEmpty(request.ServedProgramAreaIds), cancellationToken))
        {
            return Error(nameof(request.ServedProgramAreaIds), "One or more program-area ids do not exist.");
        }

        return null;
    }

    private static List<Guid> NonEmpty(IEnumerable<Guid>? ids) =>
        ids is null ? [] : ids.Where(id => id != Guid.Empty).ToList();

    private static ValidationError Error(string identifier, string message) =>
        new() { Identifier = identifier, ErrorMessage = message };

    private static List<BankAccount>? ToBankAccounts(UpdatePartnerCommand request) =>
        request.BankAccounts?
            .Select(input => BankAccount.Create(
                input.AccountNo, input.AccountName, input.BankName, input.Branch, input.Address,
                input.SwiftCode, input.Iban, input.Currency, input.IsOfficial))
            .ToList();
}
