using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.Specifications;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.CreatePartner;

/// <summary>
/// Builds and persists the Partner aggregate. Stateless input validation runs in the pipeline first; the
/// referenced catalogue ids are then verified to exist through each catalogue's own repository, returning
/// Result.Invalid on the first unknown id. The command's primitives are resolved by
/// <see cref="PartnerMappers"/> and applied through the aggregate's focused setters.
/// </summary>
public sealed class CreatePartnerCommandHandler(
    IPartnerRepository repository,
    ICountryRepository countryRepository,
    ICityRepository cityRepository,
    IProgramAreaRepository programAreaRepository,
    IPartnerTypeRepository partnerTypeRepository,
    IRedFlagRepository redFlagRepository,
    TimeProvider timeProvider,
    IPartnerCatalogueNameResolver names,
    ITagRepository tags)
    : IRequestHandler<CreatePartnerCommand, Result<PartnerDto>>
{
    public async ValueTask<Result<PartnerDto>> Handle(CreatePartnerCommand request, CancellationToken cancellationToken)
    {
        // First, and deliberately before the catalogue references: a duplicate name is the likeliest mistake and
        // the only one the user sees on a field they typed, so it should not be masked by a message about an id
        // they picked from a list.
        //
        // This is not the guarantee — the unique index on NormalizedName is, and it holds when two writers each
        // check before the other writes. This is the sentence on the field.
        var duplicate = await repository.FirstOrDefaultAsync(
            new PartnerByNameSpecification(request.Name), cancellationToken);
        if (duplicate is not null)
        {
            return Result<PartnerDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = $"A partner named '{request.Name.Trim()}' already exists.",
            });
        }

        var invalid = await ValidateCatalogueReferencesAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return Result<PartnerDto>.Invalid(invalid);
        }

        // A new partner holds nothing, so any retired tag named here is a new assignment and is refused.
        if (await TagAssignment.VerifyAsync(tags, request.TagIds, held: [], cancellationToken) is { } tagError)
        {
            return Result<PartnerDto>.Invalid(tagError);
        }

        var initialStatus = string.IsNullOrWhiteSpace(request.Status)
            ? null
            : SmartEnum<PartnerStatus>.FromName(request.Status, ignoreCase: true);

        var email = PartnerMappers.ToEmail(request.Email!);

        // The validator guarantees line 1 and the country are present whenever any address part was supplied, so
        // the anchor is what decides whether there is an address at all.
        var phone = request.Phone is null ? null : PartnerMappers.ToPhone(request.Phone);
        var address = string.IsNullOrWhiteSpace(request.AddressLine1)
            ? null
            : PartnerMappers.ToAddress(
                request.AddressLine1, request.AddressLine2, request.AddressCityId,
                request.AddressState, request.AddressPostalCode, request.AddressCountryId!.Value);

        // Required core at birth, then the editable profile through the aggregate's focused setters.
        var partner = PartnerAggregate.Create(
            request.Name, timeProvider.GetUtcNow(), request.PartnerTypeId!.Value, email, phone, address, initialStatus);

        partner.SetContactDetails(email, phone, address, request.Website);
        partner.SetPartnerType(request.PartnerTypeId!.Value);
        partner.SetAssessment(request.RecommendationSummary, request.RedFlagIds);
        partner.SetCountries(request.CountryIds);
        partner.SetServedProgramAreas(request.ServedProgramAreaIds);
        partner.SetProgramAreaJudgements(ToProgramAreaJudgements(request));
        partner.ReplaceBankAccounts(ToBankAccounts(request));
        partner.SetTags(request.TagIds);

        await repository.AddAsync(partner, cancellationToken);

        // A partner created a moment ago has no primary contact, so pass null rather than look one up — the
        // lookup would only confirm the absence. When the create surface begins accepting a primary contact,
        // this passes the adopted contact instead (see accept-primary-contact-on-partner-create).
        var catalogueNames = await names.ResolveAsync(partner, primaryContact: null, cancellationToken);

        return Result<PartnerDto>.Success(PartnerMappers.ToDto(partner, catalogueNames));
    }

    /// <summary>Verifies every referenced catalogue id exists, in a fixed order, reporting only the first
    /// catalogue that fails. Absent or empty ids are skipped — requiring them is the validator's job.</summary>
    private async Task<ValidationError?> ValidateCatalogueReferencesAsync(
        CreatePartnerCommand request, CancellationToken cancellationToken)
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


        // Both fields reference the ProgramAreas catalogue, so they resolve in one lookup — the pinned check
        // order keeps program areas as a single fourth step. On failure, report the field the unknown id came
        // from rather than a merged identifier the caller never sent.
        var servedIds = NonEmpty(request.ServedProgramAreaIds);
        var judgedIds = NonEmpty(request.ProgramAreaJudgements?.Select(j => j.ProgramAreaId));
        if (!await programAreaRepository.AllExistAsync(servedIds.Concat(judgedIds), cancellationToken))
        {
            return await programAreaRepository.AllExistAsync(servedIds, cancellationToken)
                ? Error(nameof(request.ProgramAreaJudgements), "One or more program-area ids do not exist.")
                : Error(nameof(request.ServedProgramAreaIds), "One or more program-area ids do not exist.");
        }

        if (!await redFlagRepository.AllExistAsync(NonEmpty(request.RedFlagIds), cancellationToken))
        {
            return Error(nameof(request.RedFlagIds), "One or more red flag ids do not exist.");
        }

        return null;
    }

    private static List<Guid> NonEmpty(IEnumerable<Guid>? ids) =>
        ids is null ? [] : ids.Where(id => id != Guid.Empty).ToList();

    private static ValidationError Error(string identifier, string message) =>
        new() { Identifier = identifier, ErrorMessage = message };

    private static List<ProgramAreaAssignment>? ToProgramAreaJudgements(CreatePartnerCommand request) =>
        request.ProgramAreaJudgements?
            .Select(pa => ProgramAreaAssignment.Create(pa.ProgramAreaId, PartnerMappers.ToProgramAreaRole(pa.Role)))
            .ToList();

    private static List<BankAccount>? ToBankAccounts(CreatePartnerCommand request) =>
        request.BankAccounts?
            .Select(input => BankAccount.Create(
                input.AccountNo, input.AccountName, input.BankName, input.Branch, input.Address,
                input.SwiftCode, input.Iban, input.Currency, input.IsOfficial))
            .ToList();
}
