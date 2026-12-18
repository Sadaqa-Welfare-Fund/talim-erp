namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// The contact counts behind the list header and the home dashboard's contacts card: how large the directory is,
/// how much of it is live, how much of it belongs to a partner, and how it splits by kind, channel, country and
/// language.
/// <para>
/// Follows the SRM statistics shape — <c>Total</c>, then scalars, then breakdowns — and reuses
/// <see cref="StatisticCountResponse"/> for every bucket. The endpoint takes no parameters, so this describes
/// every contact there is.
/// </para>
///
/// <para><b>There is no status breakdown, and none is missing.</b> A contact has no lifecycle: its activity is a
/// boolean, reported as <paramref name="Active"/>. <c>Total</c> is the only member every module's statistics
/// share.</para>
///
/// <para><b>What sums and what does not.</b> The prefix says which. Each <c>By…</c> axis is a partition: every
/// contact falls in exactly one bucket and the counts sum to <c>Total</c>. The closed axes carry every member of
/// their SmartEnum, zero counts included, in member order — followed by an <c>Unspecified</c> bucket for contacts
/// with no value recorded. That bucket is NOT a member of the enum and is never a value anything can be set to,
/// and it is always present on a closed axis, even at zero. A <c>With…</c> axis, by contrast, is a <b>tally</b>
/// over a multi-valued axis — a contact appears once per value it carries and not at all if it carries none, so
/// its counts bear no arithmetic relation to <paramref name="Total"/>.</para>
///
/// <para><b>The open <c>ByCountry</c> axis carries its <c>Unspecified</c> bucket differently.</b> It publishes
/// only countries actually in use, so the bucket appears there ONLY when at least one contact has no country
/// recorded — at zero it is omitted entirely rather than published empty. When it does appear it comes FIRST,
/// ahead of the count-descending order, so a client capping the axis does not discard it. Either way the axis
/// still sums to <c>Total</c>: with the bucket when it is present, without it when it is not, because "not
/// present" there means the count really is zero. A consumer must therefore identify that bucket <b>by its id</b>
/// — <c>"Unspecified"</c> — never by assuming it sits at index 0, since whether it is there at all, and where,
/// depends on the data.</para>
///
/// <para>
/// Note that <paramref name="ByCountry"/> is a partition here while the partner statistics publish
/// <c>WithOperatingCountry</c> as a tally. A contact belongs to one country; a partner operates in several. The
/// prefixes carry that difference so a client consuming both needs no per-module knowledge.
/// </para>
/// </summary>
/// <param name="Total">Every contact, active or not.</param>
/// <param name="Active">Contacts flagged active. The complement — deactivated — is <paramref name="Total"/> minus
/// this.</param>
/// <param name="LinkedToPartner">Contacts belonging to a partner rather than standing alone. There is deliberately
/// no breakdown bucketed by partner: partners are an aggregate, not a catalogue, so such an axis would grow with
/// the business and have no bound on its size.</param>
/// <param name="PrimaryForPartner">Contacts marked as a partner's primary contact. This counts <b>contacts</b>. It
/// equals the number of partners holding a primary only while the write path keeps the marker unique — an
/// application invariant, not a database one, since the index on the marker column is not unique — so it must not
/// be described as a count of partners.</param>
/// <param name="WhatsappReachable">Contacts with a WhatsApp number recorded.</param>
/// <param name="EmergencyContactOnFile">Contacts with an emergency contact number recorded.</param>
/// <param name="ByContactType">Partition over the contact type; carries every member, zero counts included, then
/// an <c>Unspecified</c> bucket for contacts with no contact type recorded.</param>
/// <param name="ByPreferredChannel">Partition over the preferred channel; carries every member, zero counts
/// included, then an <c>Unspecified</c> bucket for contacts with no preferred channel recorded.</param>
/// <param name="ByCountry">Partition over the country catalogue — one per contact; carries only countries in use,
/// ordered by count descending. Unlike the closed axes, this one's <c>Unspecified</c> bucket is not always
/// there: it appears only when at least one contact has no country recorded, and when it does it comes first,
/// ahead of the count ordering. A consumer must identify it by id, not by index 0.</param>
/// <param name="WithLanguage">Tally over the languages spoken; only languages in use, ordered by count
/// descending.</param>
public sealed record ContactStatisticsResponse(
    int Total,
    int Active,
    int LinkedToPartner,
    int PrimaryForPartner,
    int WhatsappReachable,
    int EmergencyContactOnFile,
    IReadOnlyList<StatisticCountResponse> ByContactType,
    IReadOnlyList<StatisticCountResponse> ByPreferredChannel,
    IReadOnlyList<StatisticCountResponse> ByCountry,
    IReadOnlyList<StatisticCountResponse> WithLanguage);
