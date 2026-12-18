using Talim.Erp.Srm.Application.Contracts.Persistence;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;

namespace Talim.Erp.Srm.Application.Features.Contacts.Mappers;

/// <summary>
/// Resolves the names behind a contact's catalogue references, so a response can carry `{ id, name }` without
/// the aggregate ever knowing what a Country is.
/// <para>
/// Every handler returning a full <c>ContactDto</c> needs this — the writes as much as the read: a write
/// handler's mutation may touch no reference, but its response projects them all.
/// </para>
/// </summary>
public interface IContactCatalogueNameResolver
{
    /// <summary>Every reference a full contact response names: its country, its languages, its tags and the partner it
    /// is linked to. The partner is not a catalogue, but it is resolved the same way and folds into the same
    /// id → name map — the ids come from different tables and cannot collide.</summary>
    Task<ContactCatalogueNames> ResolveAsync(ContactAggregate contact, CancellationToken cancellationToken);

    /// <summary>
    /// Only what a page of list items shows: the countries and the linked partners. Both <c>CountryId</c> and
    /// <c>PartnerId</c> are **scalar columns** on `Contacts`, so resolving them joins no link table and the
    /// list's SQL shape is unchanged. Language names are deliberately absent — resolving them would reach into
    /// `ContactLanguages` for every row, and the list result does not show them.
    /// <para>
    /// Each reference costs one lookup for the whole page, never one per row.
    /// </para>
    /// </summary>
    Task<ContactCatalogueNames> ResolveForListAsync(
        IEnumerable<ContactAggregate> contacts, CancellationToken cancellationToken);
}

/// <inheritdoc />
public sealed class ContactCatalogueNameResolver(
    ICountryRepository countryRepository,
    ICityRepository cityRepository,
    ILanguageRepository languageRepository,
    IPartnerRepository partnerRepository,
    ITagRepository tagRepository)
    : IContactCatalogueNameResolver
{
    public async Task<ContactCatalogueNames> ResolveAsync(
        ContactAggregate contact, CancellationToken cancellationToken)
    {
        var countries = await countryRepository.ListByIdsAsync(
            contact.CountryId is { } countryId ? [countryId] : [], cancellationToken);
        var cities = await cityRepository.ListByIdsAsync(
            contact.CityId is { } cityId ? [cityId] : [], cancellationToken);
        var languages = await languageRepository.ListByIdsAsync(contact.LanguageIds, cancellationToken);

        // Retired tags included — a contact still reads back the name of a tag it carries. No tags, no lookup.
        var tags = contact.TagIds.Count == 0 ? [] : await tagRepository.ListByIdsAsync(contact.TagIds, cancellationToken);

        // An unlinked contact issues no partner lookup: there is nothing to name.
        var partners = contact.PartnerId is { } partnerId
            ? await partnerRepository.ListByIdsAsync([partnerId], cancellationToken)
            : [];

        return ContactCatalogueNames.From(
            countries.Select(c => (c.Id, c.Name)),
            cities.Select(c => (c.Id, c.Name)),
            languages.Select(l => (l.Id, l.Name)),
            partners.Select(p => (p.Id, p.Name)),
            tags.Select(t => (t.Id, t.Name)));
    }

    public async Task<ContactCatalogueNames> ResolveForListAsync(
        IEnumerable<ContactAggregate> contacts, CancellationToken cancellationToken)
    {
        var page = contacts as IReadOnlyCollection<ContactAggregate> ?? contacts.ToList();

        // One query per reference for the whole page, not one per row: the ids collapse to the handful of
        // values in use. This is what makes naming the partner affordable in a list at all. A contact with no
        // country contributes no id — OfType<Guid> drops the nulls rather than resolving them to nothing.
        var countries = await countryRepository.ListByIdsAsync(
            page.Select(c => c.CountryId).OfType<Guid>(), cancellationToken);

        // CityId is a scalar column like CountryId, and the list shows the city — same one-lookup-per-page rule.
        var cities = await cityRepository.ListByIdsAsync(
            page.Select(c => c.CityId).OfType<Guid>(), cancellationToken);

        var partnerIds = page.Where(c => c.PartnerId is not null).Select(c => c.PartnerId!.Value).ToList();
        var partners = partnerIds.Count == 0
            ? []
            : await partnerRepository.ListByIdsAsync(partnerIds, cancellationToken);

        return ContactCatalogueNames.From(
            countries.Select(c => (c.Id, c.Name)),
            cities.Select(c => (c.Id, c.Name)),
            partners.Select(p => (p.Id, p.Name)));
    }
}
