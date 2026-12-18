using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

public interface IContactRepository : IRepository<Contact>, IReadRepository<Contact>
{
    /// <summary>
    /// Loads a contact with its language link rows — the read every handler returning a full
    /// <c>ContactDto</c> needs, and the only one a full-replace write may use.
    /// <para>
    /// Deliberately not an override of the inherited <c>GetByIdAsync</c>: that resolves to <c>FindAsync</c> and
    /// silently returns the root alone, so a caller that needs the links and forgets gets empty collections
    /// rather than an error — and a full-replace setter then clears against that emptiness, erasing every
    /// language the contact had. Naming it separately keeps the dependency visible at the call site.
    /// </para>
    /// </summary>
    Task<Contact?> GetWithReferencesAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// The contact currently marked primary for this partner, or null when it has none. The root alone — a
    /// primary contact is projected without its language links, so loading them would be work the response does
    /// not show.
    /// <para>
    /// This replaces following a pointer from the partner, and costs one query even when there is no primary:
    /// absence used to be readable off the partner's own column and now is not.
    /// </para>
    /// </summary>
    Task<Contact?> GetPrimaryForPartnerAsync(Guid partnerId, CancellationToken cancellationToken);

    /// <summary>
    /// The contact rows for the supplied ids, in one lookup — so a read that references contacts can name them
    /// for a whole page without a query per row. Takes a set rather than a single id for that reason; a caller
    /// checking one id's existence passes a set of one.
    /// <para>
    /// The roots alone, unlike <see cref="GetWithReferencesAsync"/>: this serves an { id, name } projection, so
    /// the language links would be loaded and discarded. It is therefore not safe as the load for a
    /// full-replace write.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<Contact>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);

    /// <summary>
    /// The distinct language ids spoken by one partner's contacts — the partner's own language set, which is
    /// derived rather than stored (`partner-spoken-languages`).
    /// <para>
    /// Counts a contact only while it is <b>linked to that partner and active</b>. An inactive contact is not a
    /// member, so deactivating the only speaker of a language removes it from the partner on the same terms as
    /// unlinking them. Distinct at the database, so a language two contacts share comes back once.
    /// </para>
    /// <para>
    /// Lives here rather than on <c>IPartnerRepository</c> because the question is about contacts: a partner
    /// holds no language reference at all, and the FK that relates the two is on the contact.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<Guid>> ListSpokenLanguageIdsAsync(Guid partnerId, CancellationToken cancellationToken);

    /// <summary>
    /// The ids of the partners whose linked, active contacts <b>collectively</b> speak every one of the supplied
    /// languages — the set the partner list's <c>languageIds</c> filter narrows to.
    /// <para>
    /// The ANDing is over the partner's whole derived set, not per contact: a partner whose contacts speak
    /// Arabic and Bengali between them matches a filter for both, even though neither contact speaks the pair.
    /// Computed as a relational division in the database — group the matching contact-language rows by partner
    /// and keep the groups whose distinct language count equals the number requested — so no partner is
    /// materialised to decide.
    /// </para>
    /// <para>
    /// An empty input returns an empty list, and callers must not read that as "everything": a filter that was
    /// supplied and matched nothing is not the same as a filter that was absent.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<Guid>> ListPartnerIdsSpeakingAllAsync(
        IEnumerable<Guid> languageIds, CancellationToken cancellationToken);

    /// <summary>
    /// Every contact statistic in one call: the scalars, the three partitions and the language tally, each
    /// counted by the database.
    /// <para>
    /// One method rather than one per axis, as <c>IPartnerRepository.GetStatisticsAsync</c> is and for the same
    /// reason: with this many axes, a method each would be as many signatures, as many test doubles and as many
    /// chances for a handler to forget one — and returning them together keeps the query count an implementation
    /// detail, free to collapse without changing anything above the repository.
    /// </para>
    /// <para>
    /// Takes no filter because contact statistics take no parameters. Contact is audited rather than
    /// soft-deletable, so there is no query filter in play either: a deleted contact is gone, not hidden.
    /// </para>
    /// <para>
    /// Returns ids, not names, and only the values that have rows. Naming the open axes and seeding the empty
    /// members of the closed ones are decisions about the response, made where the response is built.
    /// </para>
    /// </summary>
    Task<ContactStatisticCounts> GetStatisticsAsync(CancellationToken cancellationToken);
}
