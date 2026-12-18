using Talim.Erp.Srm.Domain.Contacts.Enums;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>
/// Every contact count, as the database returns them: raw numbers keyed by the value they belong to, with none of
/// the response's decisions applied yet — no seeded members, no ordering, no catalogue names.
/// <para>
/// There is no status here and none is missing: a contact's activity is a boolean, carried as
/// <paramref name="Active"/>.
/// </para>
/// </summary>
/// <param name="Total">Every contact, active or not.</param>
/// <param name="Active">Contacts flagged active.</param>
/// <param name="LinkedToPartner">Contacts belonging to a partner.</param>
/// <param name="PrimaryForPartner">Contacts marked as some partner's primary. Counts contacts, not partners.</param>
/// <param name="WhatsappReachable">Contacts with a WhatsApp number recorded.</param>
/// <param name="EmergencyContactOnFile">Contacts with an emergency contact number recorded.</param>
/// <param name="ByContactType">Partition over the contacts that have a contact type recorded — sums to
/// <paramref name="Total"/> together with <paramref name="ContactTypeUnspecified"/>.</param>
/// <param name="ByPreferredChannel">Partition over the contacts that have a preferred channel recorded — sums to
/// <paramref name="Total"/> together with <paramref name="PreferredChannelUnspecified"/>.</param>
/// <param name="ByCountry">Partition keyed by Countries row id, over the contacts that have a country recorded —
/// one country per contact, so it sums to <paramref name="Total"/> together with
/// <paramref name="CountryUnspecified"/>. The partner equivalent is a tally; the cardinality differs, not the
/// concept.</param>
/// <param name="WithLanguage">Tally keyed by Languages row id. A contact appears once per language it speaks, so
/// this does not sum to <paramref name="Total"/>.</param>
/// <param name="ContactTypeUnspecified">Contacts with no contact type recorded. Counted rather than dropped so
/// <paramref name="ByContactType"/> keeps summing to <paramref name="Total"/>.</param>
/// <param name="PreferredChannelUnspecified">Contacts with no preferred channel recorded.</param>
/// <param name="CountryUnspecified">Contacts with no country recorded.</param>
public sealed record ContactStatisticCounts(
    int Total,
    int Active,
    int LinkedToPartner,
    int PrimaryForPartner,
    int WhatsappReachable,
    int EmergencyContactOnFile,
    IReadOnlyDictionary<ContactType, int> ByContactType,
    IReadOnlyDictionary<ContactChannel, int> ByPreferredChannel,
    IReadOnlyDictionary<Guid, int> ByCountry,
    IReadOnlyDictionary<Guid, int> WithLanguage,
    int ContactTypeUnspecified,
    int PreferredChannelUnspecified,
    int CountryUnspecified);
