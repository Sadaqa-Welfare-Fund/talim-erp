using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Common;
using Talim.Erp.Srm.Domain.Common.Tags;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Domain.Contacts.Events;

namespace Talim.Erp.Srm.Domain.Contacts.Aggregates;

/// <summary>
/// A partner's contact person — who to talk to, their role and channels. Second aggregate of the SRM domain.
/// Optionally linked to a Partner via <see cref="PartnerId"/> (1:N today; the schema foresees a future M2M).
/// Catalogue references are by id: the country as a scalar, the languages through link entities — the contact
/// never navigates into the Country or Language aggregates. Audit columns are stamped centrally by the
/// SharedKernel interceptor; domain code never writes them.
/// </summary>
public sealed class Contact : AuditableEntity, IAggregateRoot
{
    private readonly List<ContactLanguage> _languages = new();
    private readonly List<ContactTag> _tags = new();
    private readonly List<EmailAddress> _additionalEmails = new();
    private readonly List<PhoneNumber> _additionalPhones = new();

    private Contact()
    {
    }

    private Contact(string name)
    {
        Id = Guid.NewGuid();
        Name = name;
    }

    public string Name { get; private set; } = string.Empty;
    public string? JobTitle { get; private set; }
    public Guid? CityId { get; private set; }

    // Country is referenced by id (FK to the Countries catalogue), optional: a contact recorded in a hurry may
    // have no location yet. A scalar rather than a link entity: a contact has at most one country, which is
    // PartnerTypeId's shape, not PartnerCountry's.
    public Guid? CountryId { get; private set; }

    public EmailAddress Email { get; private set; } = null!;
    public PhoneNumber Phone { get; private set; } = null!;
    public PhoneNumber? Whatsapp { get; private set; }
    public PhoneNumber? EmergencyContact { get; private set; }

    /// <summary>Preferred way to reach the contact. The channel it names must be populated — see
    /// <see cref="SetChannels"/>, which owns the whole channel slice for that reason. Optional: a contact with
    /// no preference is a legitimate state.</summary>
    public ContactChannel? PreferredChannel { get; private set; }

    public ContactType? ContactType { get; private set; }

    /// <summary>Whether the contact is active. A two-state flag, not a status machine — the directory
    /// (Supplier) precedent. A contact is born active.</summary>
    public bool IsActive { get; private set; } = true;

    /// <summary>The partner this contact belongs to. Optional (SET NULL on partner delete). 1:N for now.</summary>
    public Guid? PartnerId { get; private set; }

    /// <summary>
    /// The partner this contact is the primary one for, or null. Only ever equal to <see cref="PartnerId"/> or
    /// null — a contact cannot be a partner's primary without being that partner's contact, and the database
    /// enforces the same agreement at commit.
    /// <para>
    /// The marker lives here rather than as a pointer on the partner so that it cannot outlive the link: a
    /// contact that leaves takes it along, which makes the whole rule one aggregate's business.
    /// </para>
    /// <para>
    /// Unrelated to <see cref="ContactType"/>. The type is the hat the person wears; this names which single
    /// contact a partner treats as its main one. A partner's primary need not be typed <c>Primary</c>, and a
    /// contact typed <c>Primary</c> is nobody's marker by that fact alone.
    /// </para>
    /// </summary>
    public Guid? PrimaryForPartnerId { get; private set; }

    // The language references are exposed twice, and neither form is redundant. The navigation is the only
    // shape a query predicate can translate into SQL — the list filters are built on it. The id projection
    // runs in memory and serves mappers; it cannot appear in a Where clause, so it is not a substitute.
    public IReadOnlyCollection<ContactLanguage> Languages => _languages;
    public IReadOnlyCollection<Guid> LanguageIds => _languages.Select(l => l.LanguageId).ToList();

    // Same pair as the languages: the navigation for the list filter, the projection for mappers and the
    // write-path check of which tags the contact already holds.
    public IReadOnlyCollection<ContactTag> Tags => _tags;
    public IReadOnlyCollection<Guid> TagIds => _tags.Select(t => t.TagId).ToList();

    public IReadOnlyCollection<EmailAddress> AdditionalEmails => _additionalEmails.AsReadOnly();
    public IReadOnlyCollection<PhoneNumber> AdditionalPhones => _additionalPhones.AsReadOnly();

    /// <summary>
    /// Creates a new contact from its required core, so the aggregate is valid the moment it exists. Everything
    /// else — the contact type, the preferred channel, the job title, WhatsApp, the emergency contact, the
    /// location, the languages, the additional channels and the partner link — is applied afterwards through
    /// the focused setters an update already uses.
    /// <para>
    /// The preferred channel used to be a parameter here, restricted to Email or Phone so the channel invariant
    /// held by construction. It is optional now, so there is nothing to hold: a contact with no preference is a
    /// legitimate state. The create-time restriction against preferring WhatsApp survives only in
    /// <c>CreateContactCommandValidator</c>, which is what produces the 400 — the backstop for a caller
    /// bypassing the pipeline is gone, deliberately.
    /// </para>
    /// </summary>
    public static Contact Create(
        string name,
        DateTimeOffset nowUtc,
        EmailAddress email,
        PhoneNumber phone)
    {
        Guard.Against.NullOrWhiteSpace(name);
        Guard.Against.Null(email);
        Guard.Against.Null(phone);

        var contact = new Contact(name.Trim())
        {
            Email = email,
            Phone = phone,
        };

        contact.RegisterDomainEvent(new ContactCreatedDomainEvent(contact.Id, contact.Name, nowUtc));
        return contact;
    }

    public void Rename(string name)
    {
        Guard.Against.NullOrWhiteSpace(name);
        Name = name.Trim();
    }

    /// <summary>
    /// Replaces the contact's channels and the preference over them in full.
    /// <para>
    /// One setter owns all five deliberately. The other setters here are orthogonal — replacing the languages
    /// cannot invalidate what the location established — but the preferred channel is not orthogonal to
    /// anything: it names a channel, and that channel has to be populated. Split across separate setters, one
    /// clearing the WhatsApp number would leave the preference pointing at nothing, and the setter that broke
    /// the invariant would not even name it. The channel set is what must change together, so it is one slice,
    /// and the invariant is checked once, here, against everything the caller supplied.
    /// </para>
    /// </summary>
    public void SetChannels(
        EmailAddress email,
        PhoneNumber phone,
        PhoneNumber? whatsapp,
        PhoneNumber? emergency,
        ContactChannel? preferred)
    {
        Guard.Against.Null(email);
        Guard.Against.Null(phone);

        // Validated before anything is assigned: a rejected call leaves the contact exactly as it was.
        if (!IsPopulated(preferred, whatsapp))
        {
            throw new BusinessRuleViolationException(
                $"Preferred channel '{preferred?.Name}' requires that channel to be set on the contact.");
        }

        Email = email;
        Phone = phone;
        Whatsapp = whatsapp;
        EmergencyContact = emergency;
        PreferredChannel = preferred;
    }

    public void SetJobTitle(string? jobTitle) => JobTitle = Normalize(jobTitle);

    /// <summary>
    /// Replaces where the contact is. Both absent is legal — a contact recorded in a hurry has no location yet.
    /// A country on its own is legal too: knowing the country and not the city is a real state.
    /// <para>
    /// A city without a country is not, and is refused here rather than silently accepted: the city catalogue is
    /// parented by country, so a city with no country is a reference whose parent nobody named. Whether the city
    /// actually belongs to that country stays the handlers' check — the aggregate cannot see the catalogue.
    /// </para>
    /// <para>
    /// <c>null</c> and <see cref="Guid.Empty"/> are different: the first is an absent value, the second is a
    /// broken one, and only the first is accepted.
    /// </para>
    /// </summary>
    public void SetLocation(Guid? countryId, Guid? cityId)
    {
        if (countryId is { } country)
        {
            Guard.Against.Default(country, nameof(countryId));
        }

        if (cityId is { } city)
        {
            Guard.Against.Default(city, nameof(cityId));
        }

        if (cityId is not null && countryId is null)
        {
            throw new BusinessRuleViolationException(
                "A contact's city cannot be recorded without its country.");
        }

        CountryId = countryId;
        CityId = cityId;
    }

    public void SetContactType(ContactType? contactType) => ContactType = contactType;

    /// <summary>Replaces the language references in full; supplied ids become the complete set.</summary>
    public void SetLanguages(IEnumerable<Guid>? languageIds)
    {
        _languages.Clear();
        foreach (var id in Distinct(languageIds))
        {
            _languages.Add(new ContactLanguage(id));
        }
    }

    /// <summary>Replaces the tag references in full — diffed, so a tag the contact keeps keeps its link row.
    /// Whether each id exists, and whether a retired one may be added, is the handlers' check.</summary>
    public void SetTags(IEnumerable<Guid>? tagIds) => TagLinks.Replace(_tags, tagIds, id => new ContactTag(id));

    /// <summary>Replaces the secondary email addresses in full.</summary>
    public void SetAdditionalEmails(IEnumerable<EmailAddress>? emails) => Replace(_additionalEmails, emails);

    /// <summary>Replaces the secondary phone numbers in full.</summary>
    public void SetAdditionalPhones(IEnumerable<PhoneNumber>? phones) => Replace(_additionalPhones, phones);

    /// <summary>Links (or unlinks) this contact to a partner. Existence of the id is validated in the application.
    /// Idempotent — a link to the value already held raises nothing. Raises
    /// <see cref="ContactPartnerLinkChangedDomainEvent"/> on a real change so the contact's activity log records
    /// the move (the partner id is null on unlink).
    /// <para>
    /// Leaving a partner drops the primary marker with it. This is the whole of the reported defect: a contact
    /// that walked away used to leave the partner still naming it as primary, because the marker lived on the
    /// partner and nothing on this path knew to clear it.
    /// </para></summary>
    public void LinkToPartner(Guid? partnerId, DateTimeOffset nowUtc)
    {
        if (PartnerId == partnerId)
        {
            return;
        }

        // Captured before the assignment: the marker being dropped belongs to the partner being LEFT, and that
        // is the partner whose activity log records it. Reading PartnerId after the write yields the new one.
        var leftPartnerId = PrimaryForPartnerId;

        PartnerId = partnerId;
        RegisterDomainEvent(new ContactPartnerLinkChangedDomainEvent(Id, partnerId, nowUtc));

        if (leftPartnerId is { } previous)
        {
            PrimaryForPartnerId = null;
            RegisterDomainEvent(new ContactPrimaryForPartnerChangedDomainEvent(Id, previous, null, nowUtc));
        }
    }

    /// <summary>
    /// Records that the contact was edited, naming the fields detection saw move — minus the ones that already
    /// announce themselves.
    /// <para>
    /// Called after the setters rather than by one of them: a full replace runs every setter unconditionally,
    /// so "what changed" is only knowable once they have all finished.
    /// </para>
    /// </summary>
    public void RecordUpdated(DateTimeOffset nowUtc, IReadOnlyCollection<string> detectedFields)
    {
        if (UpdatedFields.Report(detectedFields, FieldsRecordedByTheirOwnEvent) is not { } fields)
        {
            return;
        }

        RegisterDomainEvent(new ContactUpdatedDomainEvent(Id, fields.Names, nowUtc));
    }

    /// <summary><see cref="LinkToPartner"/> raises <c>ContactPartnerLinkChangedDomainEvent</c>, and where it
    /// drops a primary marker it raises <c>ContactPrimaryForPartnerChangedDomainEvent</c> as well — so both
    /// fields it writes already have rows of their own, and an edit that moved only those must not add a
    /// redundant line beside them.
    /// <para>
    /// The tell for growing this list: every setter on this aggregate that takes a <c>nowUtc</c> is a setter
    /// that raises an event.
    /// </para></summary>
    private static readonly IReadOnlySet<string> FieldsRecordedByTheirOwnEvent =
        new HashSet<string>(StringComparer.Ordinal) { nameof(PartnerId), nameof(PrimaryForPartnerId) };

    /// <summary>Marks this contact as the given partner's primary. Legal only while linked to that same partner —
    /// the database agrees at commit, but the aggregate refuses first so a caller gets a business-rule violation
    /// rather than a driver error. A no-op when the marker is already held.</summary>
    public void MarkPrimaryFor(Guid partnerId, DateTimeOffset nowUtc)
    {
        Guard.Against.Default(partnerId);

        if (PartnerId != partnerId)
        {
            throw new BusinessRuleViolationException(
                "A contact can only be a partner's primary while it is linked to that partner.");
        }

        if (PrimaryForPartnerId == partnerId)
        {
            return;
        }

        PrimaryForPartnerId = partnerId;
        RegisterDomainEvent(new ContactPrimaryForPartnerChangedDomainEvent(Id, partnerId, Id, nowUtc));
    }

    /// <summary>
    /// Drops the marker. A no-op when this contact holds none.
    /// <para>
    /// <paramref name="supersededBy"/> names the contact taking the marker when this clear is one half of a
    /// handover, and travels on the event so the partner's log records the handover as a single decision rather
    /// than a "cleared" and a "set to B" sharing one timestamp. Left null for a clear that stands alone.
    /// </para>
    /// </summary>
    public void ClearPrimaryMarker(DateTimeOffset nowUtc, Guid? supersededBy = null)
    {
        if (PrimaryForPartnerId is not { } partnerId)
        {
            return;
        }

        PrimaryForPartnerId = null;
        RegisterDomainEvent(new ContactPrimaryForPartnerChangedDomainEvent(
            Id, partnerId, null, nowUtc, supersededByContactId: supersededBy));
    }

    /// <summary>
    /// Activeness is a two-state flag, matching the directory (Supplier) precedent rather than a status machine —
    /// there is no status enum. Both moves are idempotent (a flip to the state already held raises nothing) and
    /// raise a domain event on a real change so the activity log records who took the contact on/offline and when.
    /// The domain reads no clock — <paramref name="nowUtc"/> is supplied by the caller.
    ///   Activate   : IsActive = true
    ///   Deactivate : IsActive = false
    /// </summary>
    public void Activate(DateTimeOffset nowUtc)
    {
        if (IsActive)
        {
            return;
        }

        IsActive = true;
        RegisterDomainEvent(new ContactActivatedDomainEvent(Id, nowUtc));
    }

    public void Deactivate(DateTimeOffset nowUtc)
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;
        RegisterDomainEvent(new ContactDeactivatedDomainEvent(Id, nowUtc));
    }

    /// <summary>Whether the named channel carries a value. A null preference names nothing and so requires
    /// nothing. Email and phone are required on every contact, so naming either is always valid; WhatsApp is
    /// the only channel a caller can name while leaving it empty.</summary>
    private static bool IsPopulated(ContactChannel? channel, PhoneNumber? whatsapp)
    {
        if (channel is null || channel == ContactChannel.Email || channel == ContactChannel.Phone)
        {
            return true;
        }

        return channel == ContactChannel.WhatsApp && whatsapp is not null;
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static IEnumerable<Guid> Distinct(IEnumerable<Guid>? ids) =>
        ids is null ? [] : ids.Where(id => id != Guid.Empty).Distinct();

    private static void Replace<T>(List<T> target, IEnumerable<T>? source)
    {
        target.Clear();
        if (source is null)
        {
            return;
        }

        foreach (var item in source)
        {
            if (item is not null && !target.Contains(item))
            {
                target.Add(item);
            }
        }
    }
}
