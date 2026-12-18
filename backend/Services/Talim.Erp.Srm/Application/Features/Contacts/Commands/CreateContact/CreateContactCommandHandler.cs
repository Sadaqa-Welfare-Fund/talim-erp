using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Common.Tags;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;

namespace Talim.Erp.Srm.Application.Features.Contacts.Commands.CreateContact;

/// <summary>
/// Builds and persists the Contact aggregate for every entry in the submission. Stateless input validation runs
/// in the pipeline first; every entry's referenced ids are then verified to exist, one pass over the whole
/// batch rather than one per contact, before anything is created.
/// <para>
/// <strong>All-or-nothing, and nothing is staged until everything is known good.</strong> A failure
/// <see cref="Result{T}"/> returned after staging is discarded by <c>TransactionBehavior</c>, which clears the
/// change tracker rather than committing — but relying on that would make the guarantee a safety net's job.
/// <see cref="ValidateReferencesAsync"/> runs to completion, collecting every bad reference across every entry,
/// before the create loop below adds a single aggregate to the repository.
/// </para>
/// <para>
/// The whole loop runs inside this one handler invocation, so it stays one <c>DbContext</c>, one transaction,
/// one <c>ITransactional</c>.
/// </para>
/// </summary>
public sealed class CreateContactCommandHandler(
    IContactRepository repository,
    ICountryRepository countryRepository,
    ICityRepository cityRepository,
    ILanguageRepository languageRepository,
    IPartnerRepository partnerRepository,
    TimeProvider timeProvider,
    IContactCatalogueNameResolver names,
    ITagRepository tagRepository)
    : IRequestHandler<CreateContactCommand, Result<IReadOnlyList<ContactDto>>>
{
    public async ValueTask<Result<IReadOnlyList<ContactDto>>> Handle(
        CreateContactCommand request, CancellationToken cancellationToken)
    {
        var errors = await ValidateReferencesAsync(request.Contacts, cancellationToken);

        // One tag lookup for the whole batch: it judges every entry in memory and names the tags afterwards.
        var tags = await ListNamedTagsAsync(request.Contacts, cancellationToken);
        errors.AddRange(TagErrors(request.Contacts, tags));

        if (errors.Count > 0)
        {
            return Result<IReadOnlyList<ContactDto>>.Invalid(errors);
        }

        var contacts = new List<ContactAggregate>();

        foreach (var item in request.Contacts)
        {
            var email = ContactMappers.ToEmail(item.Email!);
            var phone = ContactMappers.ToPhone(item.Phone!);
            var preferred = ContactMappers.ToPreferredChannel(item.PreferredChannel);

            // Required core at birth, then the editable profile through the aggregate's focused setters.
            var contact = ContactAggregate.Create(
                item.Name,
                timeProvider.GetUtcNow(),
                email,
                phone);

            contact.SetLocation(item.CountryId, item.CityId);
            contact.SetContactType(ContactMappers.ToContactType(item.ContactType));
            contact.SetJobTitle(item.JobTitle);
            // One setter owns the whole channel slice: the preference and the numbers it may name cannot be
            // set independently without letting the invariant break in between.
            contact.SetChannels(
                email,
                phone,
                ContactMappers.ToOptionalPhone(item.Whatsapp),
                ContactMappers.ToOptionalPhone(item.EmergencyContact),
                preferred);
            contact.SetLanguages(item.LanguageIds);
            contact.SetAdditionalEmails(ContactMappers.ToEmails(item.AdditionalEmails));
            contact.SetAdditionalPhones(ContactMappers.ToPhones(item.AdditionalPhones));
            contact.LinkToPartner(item.PartnerId, timeProvider.GetUtcNow());
            contact.SetTags(item.TagIds);

            await repository.AddAsync(contact, cancellationToken);
            contacts.Add(contact);
        }

        var catalogueNames = await ResolveNamesAsync(contacts, tags, cancellationToken);

        IReadOnlyList<ContactDto> dtos = [.. contacts.Select(c => ContactMappers.ToDto(c, catalogueNames))];

        return Result<IReadOnlyList<ContactDto>>.Success(dtos);
    }

    /// <summary>
    /// Verifies every referenced id across the whole submission, one question per catalogue rather than one
    /// per contact — a batch of fifty would otherwise cost up to two hundred round trips. A failure is reported
    /// against every entry that referenced the offending id, so the caller can mark the right row. Checks run
    /// in a fixed order — country, city, languages, partner — so a batch with two different problems reports
    /// the same one every time.
    /// </summary>
    private async Task<List<ValidationError>> ValidateReferencesAsync(
        IReadOnlyList<CreateContactItem> contacts, CancellationToken cancellationToken)
    {
        var errors = new List<ValidationError>();

        // ── Country ──────────────────────────────────────────────────────────
        // A contact has at most one country, but the catalogue answers in sets: asking for the whole distinct
        // set through AllExistAsync is the same lookup the partner write already uses for its scalar address
        // country.
        var countryRefs = contacts
            .Select((c, i) => (Index: i, c.CountryId))
            .Where(x => x.CountryId is not null)
            .ToList();
        var distinctCountries = countryRefs.Select(x => x.CountryId!.Value).Distinct().ToList();

        // The happy path is one query. The per-id fallback runs only when the set answer is "no", because
        // AllExistAsync says whether any is missing but not which.
        var unknownCountries = new HashSet<Guid>();
        if (distinctCountries.Count > 0
            && !await countryRepository.AllExistAsync(distinctCountries, cancellationToken))
        {
            foreach (var id in distinctCountries)
            {
                if (await countryRepository.AllExistAsync([id], cancellationToken))
                {
                    continue;
                }

                unknownCountries.Add(id);
                foreach (var (index, _) in countryRefs.Where(x => x.CountryId == id))
                {
                    errors.Add(Error(index, nameof(CreateContactItem.CountryId), "The country id does not exist."));
                }
            }
        }

        // ── City ─────────────────────────────────────────────────────────────
        // ExistsInCountryAsync takes a pair, not a set, so there is no single "ask once overall" question to
        // ask — the collapse here is over distinct (cityId, countryId) pairs rather than a distinct id set. A
        // batch where every contact shares one location still asks once. An entry whose country is already
        // known-bad is skipped here: asking ExistsInCountryAsync against an id that has already failed both
        // wastes a query and reports the wrong field — the city may be perfectly valid, and the country is
        // what needs fixing. The old singular handler had this same short-circuit for free, being sequential.
        var cityRefs = contacts
            .Select((c, i) => (Index: i, c.CityId, c.CountryId))
            .Where(x => x.CityId is not null && x.CountryId is not null && !unknownCountries.Contains(x.CountryId!.Value))
            .ToList();
        var distinctCityPairs = cityRefs
            .Select(x => (CityId: x.CityId!.Value, CountryId: x.CountryId!.Value))
            .Distinct()
            .ToList();

        foreach (var (cityId, countryId) in distinctCityPairs)
        {
            if (await cityRepository.ExistsInCountryAsync(cityId, countryId, cancellationToken))
            {
                continue;
            }

            foreach (var (index, _, _) in cityRefs.Where(x => x.CityId == cityId && x.CountryId == countryId))
            {
                errors.Add(Error(
                    index,
                    nameof(CreateContactItem.CityId),
                    "The city id does not name a city of the selected country."));
            }
        }

        // ── Languages ────────────────────────────────────────────────────────
        // Every language id named anywhere in the batch, flattened with the index of the entry that named it —
        // one entry can name several, so this is not a simple (index, id) projection like the scalar fields.
        var languageRefs = contacts
            .SelectMany((c, i) => NonEmpty(c.LanguageIds).Select(id => (Index: i, LanguageId: id)))
            .ToList();
        var distinctLanguages = languageRefs.Select(x => x.LanguageId).Distinct().ToList();

        if (distinctLanguages.Count > 0
            && !await languageRepository.AllExistAsync(distinctLanguages, cancellationToken))
        {
            foreach (var id in distinctLanguages)
            {
                if (await languageRepository.AllExistAsync([id], cancellationToken))
                {
                    continue;
                }

                foreach (var (index, _) in languageRefs.Where(x => x.LanguageId == id))
                {
                    errors.Add(Error(
                        index, nameof(CreateContactItem.LanguageIds), "One or more language ids do not exist."));
                }
            }
        }

        // ── Partner ──────────────────────────────────────────────────────────
        // IPartnerRepository has no AllExistAsync — ListByIdsAsync already returns the rows that DO exist for
        // the whole distinct set in one query, so the found/missing split costs one round trip on both the
        // happy and the error path; there is no separate per-id fallback to write here.
        // No `!= Guid.Empty` guard: `CreateContactItemValidator` now rejects an empty PartnerId before the
        // handler runs, same as it already did for CountryId — a Guid.Empty here would mean the pipeline
        // validation was bypassed, not that this check should silently let it through.
        var partnerRefs = contacts
            .Select((c, i) => (Index: i, c.PartnerId))
            .Where(x => x.PartnerId is not null)
            .ToList();
        var distinctPartners = partnerRefs.Select(x => x.PartnerId!.Value).Distinct().ToList();

        if (distinctPartners.Count > 0)
        {
            var found = (await partnerRepository.ListByIdsAsync(distinctPartners, cancellationToken))
                .Select(p => p.Id)
                .ToHashSet();

            foreach (var id in distinctPartners.Where(id => !found.Contains(id)))
            {
                foreach (var (index, _) in partnerRefs.Where(x => x.PartnerId == id))
                {
                    errors.Add(Error(index, nameof(CreateContactItem.PartnerId), "The partner id does not exist."));
                }
            }
        }

        return errors;
    }

    /// <summary>
    /// The names behind every reference in the batch, one lookup per catalogue rather than one per contact.
    /// <para>
    /// <see cref="IContactCatalogueNameResolver.ResolveForListAsync"/> already gives country, city and partner
    /// names this way — but it is the paged list's resolver, and by that read's own contract it deliberately
    /// excludes language names, which a list row never shows. A create response does show them, so they are
    /// resolved here, directly through <see cref="ILanguageRepository"/>, with the same one-query-for-the-batch
    /// shape rather than widening what every list-page caller pays for.
    /// </para>
    /// </summary>
    private async Task<IReadOnlyList<Tag>> ListNamedTagsAsync(
        IReadOnlyList<CreateContactItem> contacts, CancellationToken cancellationToken)
    {
        var named = TagLinks.Normalize(contacts.SelectMany(c => c.TagIds ?? []));
        return named.Count == 0 ? [] : await tagRepository.ListByIdsAsync(named, cancellationToken);
    }

    /// <summary>Each entry judged on its own — a new contact holds nothing, so a retired tag is refused — and the
    /// error addressed to the entry that named it.</summary>
    private static IEnumerable<ValidationError> TagErrors(
        IReadOnlyList<CreateContactItem> contacts, IReadOnlyList<Tag> tags) =>
        contacts
            .Select((c, i) => (Index: i, Error: TagAssignment.Verify(tags, c.TagIds, held: [])))
            .Where(x => x.Error is not null)
            .Select(x => Error(x.Index, nameof(CreateContactItem.TagIds), x.Error!.ErrorMessage));

    private async Task<ContactCatalogueNames> ResolveNamesAsync(
        IReadOnlyList<ContactAggregate> contacts, IReadOnlyList<Tag> tags, CancellationToken cancellationToken)
    {
        var partial = await names.ResolveForListAsync(contacts, cancellationToken);

        var languageIds = contacts.SelectMany(c => c.LanguageIds).Distinct().ToList();
        var languages = languageIds.Count == 0
            ? []
            : await languageRepository.ListByIdsAsync(languageIds, cancellationToken);

        // Re-keyed off `partial` rather than returned as-is: ContactCatalogueNames exposes no merge, only
        // NameFor and the From factory, so folding the language set in means rebuilding from the same ids.
        var countryIds = contacts.Select(c => c.CountryId).OfType<Guid>().Distinct();
        var cityIds = contacts.Select(c => c.CityId).OfType<Guid>().Distinct();
        var partnerIds = contacts.Select(c => c.PartnerId).OfType<Guid>().Distinct();

        return ContactCatalogueNames.From(
            countryIds.Select(id => (id, partial.NameFor(id))),
            cityIds.Select(id => (id, partial.NameFor(id))),
            languages.Select(l => (l.Id, l.Name)),
            partnerIds.Select(id => (id, partial.NameFor(id))),
            tags.Select(t => (t.Id, t.Name)));
    }

    private static List<Guid> NonEmpty(IEnumerable<Guid>? ids) =>
        ids is null ? [] : ids.Where(id => id != Guid.Empty).ToList();

    private static ValidationError Error(int index, string field, string message) =>
        new() { Identifier = $"Contacts[{index}].{field}", ErrorMessage = message };
}
