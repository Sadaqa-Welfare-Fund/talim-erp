using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.Features.Partners.Mappers;

/// <summary>
/// Resolves the names behind a partner's catalogue references, so a response can carry `{ id, name }` without
/// the aggregate ever knowing what a Country is.
/// <para>
/// Every handler returning a full <c>PartnerDto</c> needs this — six of them, not just the read: a write
/// handler's mutation may touch no reference, but its response projects them all.
/// </para>
/// </summary>
public interface IPartnerCatalogueNameResolver
{
    /// <summary>
    /// Every catalogue a full partner response names: countries (including the address's and the primary
    /// contact's), languages, program areas (served and judged), red flags, and the partner type — plus the
    /// users its approval and MoU transitions recorded, reached through a cross-module seam rather than a
    /// repository.
    /// <para>
    /// The primary contact is a <b>parameter, not a lookup</b>, and there is deliberately no overload that
    /// fetches it. A resolver that queried for it could not be trusted after a staged write:
    /// <c>EfRepository.SaveChangesAsync</c> only stages and <c>TransactionBehavior</c> flushes after the handler
    /// returns, so a predicate over <c>Contacts.PrimaryForPartnerId</c> would read the database's pre-command
    /// state and describe the write as not having happened. Callers supply what they know — the read path and the
    /// partner-only writes load it; the primary-contact handler passes what it just staged.
    /// </para>
    /// </summary>
    Task<PartnerCatalogueNames> ResolveAsync(
        PartnerAggregate partner, ContactAggregate? primaryContact, CancellationToken cancellationToken);

    /// <summary>
    /// Only what a page of list items shows: the partner types and the address countries. Both are **scalar
    /// columns** on `Partners`, so resolving them joins no catalogue link table — the list's SQL shape is
    /// unchanged, which is the rule (`partner-aggregate-loading`). The list carries no primary contact, and no
    /// user reference either — the approval and MoU actors are the full read's business, so the list costs no
    /// user lookup.
    /// </summary>
    Task<PartnerCatalogueNames> ResolveForListAsync(
        IEnumerable<PartnerAggregate> partners, CancellationToken cancellationToken);
}

/// <inheritdoc />
/// <remarks>
/// <para>
/// <b>The contact lookup here is bounded on purpose.</b> This resolver runs inside the command handler, before
/// <c>TransactionBehavior</c> flushes, so anything it queries is read as it was <em>before</em> the command's
/// own staged write. That is precisely why the primary contact is handed in as a parameter rather than looked
/// up — a lookup would describe the command as not having happened.
/// </para>
/// <para>
/// The one query it does issue asks a different question: the languages a partner's active contacts speak. It
/// is safe only because no command returning a full partner stages a write to a contact's languages or to its
/// partner link — create and update write to Partner, and the primary-contact endpoint moves a marker that
/// affects neither. A future partner-returning command that touched either would reopen the stale-read defect
/// this class was already fixed for once, and the fix then is to hand the ids in rather than to query here.
/// </para>
/// </remarks>
public sealed class PartnerCatalogueNameResolver(
    ICountryRepository countryRepository,
    ICityRepository cityRepository,
    ILanguageRepository languageRepository,
    IContactRepository contactRepository,
    IProgramAreaRepository programAreaRepository,
    IRedFlagRepository redFlagRepository,
    IPartnerTypeRepository partnerTypeRepository,
    IUserDisplayNameDirectory users,
    ITagRepository tagRepository)
    : IPartnerCatalogueNameResolver
{
    public async Task<PartnerCatalogueNames> ResolveAsync(
        PartnerAggregate partner, ContactAggregate? primaryContact, CancellationToken cancellationToken)
    {
        // The address country is a Countries reference like any other, so it unions into the same lookup —
        // exactly as the write path already unions it when checking existence. The primary contact's country
        // joins on the same terms, which is what makes carrying the contact cost no extra query — and is why the
        // contact arrives as a parameter rather than being layered on after the lookup has already run.
        IEnumerable<Guid> countryIds = partner.CountryIds;
        // The city references join the same fold: the primary contact's city today, the address's own city
        // beside it — both are Cities rows and both project as { id, name } like any other reference.
        var cityIds = new List<Guid>();
        // The address is optional now, and its city is optional within it, so each contributes an id or
        // nothing — the same treatment the primary contact's location gets below. A null never reaches a
        // lookup, which would only ever come back empty.
        if (partner.Address is { } address)
        {
            countryIds = countryIds.Append(address.CountryId);
            if (address.CityId is { } addressCity)
            {
                cityIds.Add(addressCity);
            }
        }
        if (primaryContact is not null)
        {
            // The primary contact's location is optional now; a contact with no country or city contributes
            // no id rather than unioning in a null.
            if (primaryContact.CountryId is { } contactCountry)
            {
                countryIds = countryIds.Append(contactCountry);
            }

            if (primaryContact.CityId is { } contactCity)
            {
                cityIds.Add(contactCity);
            }
        }

        // Served areas and judgements both point at ProgramAreas: one lookup, not two.
        var programAreaIds = partner.ServedProgramAreaIds.Concat(partner.ProgramAreaJudgements.Select(j => j.ProgramAreaId));

        // The partner holds no language reference: its languages are the distinct union of what its linked,
        // ACTIVE contacts speak, asked of the contacts because that is where the relationship lives. One query
        // for the set, then the usual catalogue lookup to name it.
        var spokenLanguageIds = await contactRepository.ListSpokenLanguageIdsAsync(partner.Id, cancellationToken);

        var countries = await countryRepository.ListByIdsAsync(countryIds, cancellationToken);
        var cities = await cityRepository.ListByIdsAsync(cityIds, cancellationToken);
        var languages = await languageRepository.ListByIdsAsync(spokenLanguageIds, cancellationToken);
        var programAreas = await programAreaRepository.ListByIdsAsync(programAreaIds, cancellationToken);
        var redFlags = await redFlagRepository.ListByIdsAsync(partner.RedFlagIds, cancellationToken);
        var partnerTypes = await partnerTypeRepository.ListByIdsAsync([partner.PartnerTypeId], cancellationToken);
        // An untagged partner costs no tag lookup.
        var tags = partner.TagIds.Count == 0 ? [] : await tagRepository.ListByIdsAsync(partner.TagIds, cancellationToken);

        // Every actor is optional, so a partner with no recorded actor costs no user lookup. The audit columns
        // are strings; one that is not a user id (a system write) names nobody. The seam does not filter by
        // active state — an approval recorded by somebody who has since left still reads with their name.
        var actorIds = new[]
            {
                partner.ApprovedByUserId, partner.MouSignedByUserId, partner.DueDiligenceChangedByUserId,
                PartnerMappers.AuditUserId(partner.CreatedBy), PartnerMappers.AuditUserId(partner.LastModifiedBy),
            }
            .Where(id => id is not null)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();
        var actorNames = actorIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await users.GetDisplayNamesAsync(actorIds, cancellationToken);

        return PartnerCatalogueNames.From(
                countries.Select(c => (c.Id, c.Name)),
                cities.Select(c => (c.Id, c.Name)),
                languages.Select(l => (l.Id, l.Name)),
                programAreas.Select(p => (p.Id, p.Name)),
                redFlags.Select(f => (f.Id, f.Name)),
                partnerTypes.Select(t => (t.Id, t.Name)),
                tags.Select(t => (t.Id, t.Name)),
                actorNames.Select(pair => (pair.Key, pair.Value)))
            .WithPrimaryContact(primaryContact)
            .WithSpokenLanguages(spokenLanguageIds);
    }

    public async Task<PartnerCatalogueNames> ResolveForListAsync(
        IEnumerable<PartnerAggregate> partners, CancellationToken cancellationToken)
    {
        var page = partners as IReadOnlyCollection<PartnerAggregate> ?? partners.ToList();

        // Two queries for the whole page, not two per row: the ids collapse to the handful of values in use.
        // Both are scalar columns on Partners — no link table is touched, so the list's SQL shape holds.
        var partnerTypes = await partnerTypeRepository.ListByIdsAsync(
            page.Select(p => p.PartnerTypeId), cancellationToken);
        // OfType<Guid> drops the partners that have no address at all, and the ones whose address has no city:
        // it takes an IEnumerable<Guid?> and yields only the ids that exist, so neither lookup is handed a null.
        var countries = await countryRepository.ListByIdsAsync(
            page.Select(p => p.Address?.CountryId).OfType<Guid>(), cancellationToken);
        // The address city is a scalar owned column like the address country — one lookup for the page.
        var cities = await cityRepository.ListByIdsAsync(
            page.Select(p => p.Address?.CityId).OfType<Guid>(), cancellationToken);

        return PartnerCatalogueNames.From(
            partnerTypes.Select(t => (t.Id, t.Name)),
            countries.Select(c => (c.Id, c.Name)),
            cities.Select(c => (c.Id, c.Name)));
    }
}
