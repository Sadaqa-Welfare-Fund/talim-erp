using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;

namespace Talim.Erp.Srm.Application.Features.Contacts.Commands.UpdateContact;

/// <summary>
/// Replaces a contact's profile in full. Loads the contact with its references, verifies the referenced ids
/// exist, then applies the aggregate's focused setters — the same ones create uses.
/// </summary>
public sealed class UpdateContactCommandHandler(
    IContactRepository repository,
    ICountryRepository countryRepository,
    ICityRepository cityRepository,
    ILanguageRepository languageRepository,
    IPartnerRepository partnerRepository,
    IContactCatalogueNameResolver names,
    TimeProvider timeProvider,
    IAggregateChangeProbe changes,
    ITagRepository tags)
    : IRequestHandler<UpdateContactCommand, Result<ContactDto>>
{
    public async ValueTask<Result<ContactDto>> Handle(
        UpdateContactCommand request, CancellationToken cancellationToken)
    {
        // GetWithReferencesAsync, never GetByIdAsync. This is a full-replace write: loaded without its
        // languages, the contact would present an empty set and SetLanguages would clear against it, erasing
        // every language it had — with no error anywhere.
        var contact = await repository.GetWithReferencesAsync(request.Id, cancellationToken);
        if (contact is null)
        {
            return Result<ContactDto>.NotFound();
        }

        var invalid = await ValidateReferencesAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return Result<ContactDto>.Invalid(invalid);
        }

        // Held = what the loaded contact carries, so a retired tag it already has survives the edit.
        if (await TagAssignment.VerifyAsync(tags, request.TagIds, held: contact.TagIds, cancellationToken) is { } tagError)
        {
            return Result<ContactDto>.Invalid(tagError);
        }

        contact.Rename(request.Name);
        contact.SetContactType(ContactMappers.ToContactType(request.ContactType));
        contact.SetLocation(request.CountryId, request.CityId);
        contact.SetJobTitle(request.JobTitle);
        contact.SetChannels(
            ContactMappers.ToEmail(request.Email!),
            ContactMappers.ToPhone(request.Phone!),
            ContactMappers.ToOptionalPhone(request.Whatsapp),
            ContactMappers.ToOptionalPhone(request.EmergencyContact),
            ContactMappers.ToPreferredChannel(request.PreferredChannel));
        contact.SetLanguages(request.LanguageIds);
        contact.SetAdditionalEmails(ContactMappers.ToEmails(request.AdditionalEmails));
        contact.SetAdditionalPhones(ContactMappers.ToPhones(request.AdditionalPhones));
        contact.LinkToPartner(request.PartnerId, timeProvider.GetUtcNow());
        contact.SetTags(request.TagIds);

        // After the setters, before the write is staged. RecordUpdated drops PartnerId and
        // PrimaryForPartnerId from what it is handed: LinkToPartner raises events for both, so an edit that
        // moved only the link must not produce a second line beside them.
        contact.RecordUpdated(timeProvider.GetUtcNow(), changes.ModifiedPropertyNames(contact));

        await repository.UpdateAsync(contact, cancellationToken);

        var catalogueNames = await names.ResolveAsync(contact, cancellationToken);

        return Result<ContactDto>.Success(ContactMappers.ToDto(contact, catalogueNames));
    }

    /// <summary>Verifies every referenced id exists, in the same fixed order the create uses.</summary>
    private async Task<ValidationError?> ValidateReferencesAsync(
        UpdateContactCommand request, CancellationToken cancellationToken)
    {
        if (request.CountryId is { } countryId
            && !await countryRepository.AllExistAsync([countryId], cancellationToken))
        {
            return Error(nameof(request.CountryId), "The country id does not exist.");
        }

        if (request.CityId is { } cityId && request.CountryId is { } countryForCity
            && !await cityRepository.ExistsInCountryAsync(cityId, countryForCity, cancellationToken))
        {
            return Error(nameof(request.CityId),
                "The city id does not name a city of the selected country.");
        }

        if (!await languageRepository.AllExistAsync(NonEmpty(request.LanguageIds), cancellationToken))
        {
            return Error(nameof(request.LanguageIds), "One or more language ids do not exist.");
        }

        // No `!= Guid.Empty` guard: `UpdateContactCommandValidator` now rejects an empty PartnerId before the
        // handler runs, same as it already did for CountryId.
        if (request.PartnerId is { } partnerId
            && !await partnerRepository.ExistsAsync(partnerId, cancellationToken))
        {
            return Error(nameof(request.PartnerId), "The partner id does not exist.");
        }

        return null;
    }

    private static List<Guid> NonEmpty(IEnumerable<Guid>? ids) =>
        ids is null ? [] : ids.Where(id => id != Guid.Empty).ToList();

    private static ValidationError Error(string identifier, string message) =>
        new() { Identifier = identifier, ErrorMessage = message };
}
