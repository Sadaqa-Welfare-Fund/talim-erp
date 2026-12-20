using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

public sealed class ContactRepository : EfRepository<SrmDbContext, Contact>, IContactRepository
{
    private readonly SrmDbContext _dbContext;

    /// <summary>Written out rather than as a primary constructor: the context is both handed to the base
    /// repository and held here for the statistics aggregates, and capturing a primary-constructor parameter that
    /// is also passed to the base is CS9107 — an error under warnings-as-errors.</summary>
    public ContactRepository(SrmDbContext dbContext) : base(dbContext) => _dbContext = dbContext;

    public Task<Contact?> GetWithReferencesAsync(Guid id, CancellationToken cancellationToken) =>
        FirstOrDefaultAsync(new ContactByIdSpecification(id), cancellationToken);

    public Task<Contact?> GetPrimaryForPartnerAsync(Guid partnerId, CancellationToken cancellationToken) =>
        FirstOrDefaultAsync(new ContactPrimaryForPartnerSpecification(partnerId), cancellationToken);

    public async Task<IReadOnlyList<Contact>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToList();
        return distinct.Count == 0
            ? []
            : await ListAsync(new ContactsByIdsSpecification(distinct), cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> ListSpokenLanguageIdsAsync(
        Guid partnerId, CancellationToken cancellationToken) =>
        // Distinct at the database: a language two of the partner's contacts share comes back once, and no
        // contact row is materialised to work that out. IsActive is part of the predicate rather than a filter
        // applied afterwards — an inactive contact is not a member, so it must not reach the projection.
        await _dbContext.Contacts
            .Where(c => c.PartnerId == partnerId && c.IsActive)
            .SelectMany(c => c.Languages.Select(l => l.LanguageId))
            .Distinct()
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListPartnerIdsSpeakingAllAsync(
        IEnumerable<Guid> languageIds, CancellationToken cancellationToken)
    {
        var wanted = languageIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (wanted.Count == 0)
        {
            // No constraint to apply. The caller decides what that means — for the list filter it means the
            // filter was absent, which is NOT the same as it having matched nothing.
            return [];
        }

        // Relational division. Group the matching contact-language rows by partner and keep the groups whose
        // distinct language count equals the number asked for: that is what makes the AND hold across the
        // partner's whole set rather than per contact, so two contacts speaking one language each satisfy a
        // two-language filter together.
        return await _dbContext.Contacts
            .Where(c => c.PartnerId != null && c.IsActive)
            .SelectMany(c => c.Languages
                .Where(l => wanted.Contains(l.LanguageId))
                .Select(l => new { PartnerId = c.PartnerId!.Value, l.LanguageId }))
            .Distinct()
            .GroupBy(x => x.PartnerId)
            .Where(g => g.Count() == wanted.Count)
            .Select(g => g.Key)
            .ToListAsync(cancellationToken);
    }

    public async Task<ContactStatisticCounts> GetStatisticsAsync(CancellationToken cancellationToken)
    {
        // The scalars share one scan: grouping on a constant collapses the table to a single row of conditional
        // counts (COUNT(*) FILTER (WHERE …) in Postgres). An empty table produces no group at all, hence the null
        // fallback — without it a fresh environment answers 500 where it should answer "nothing yet".
        var scalars = await _dbContext.Contacts
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Active = g.Count(c => c.IsActive),
                LinkedToPartner = g.Count(c => c.PartnerId != null),
                PrimaryForPartner = g.Count(c => c.PrimaryForPartnerId != null),
                WhatsappReachable = g.Count(c => c.Whatsapp != null),
                EmergencyContactOnFile = g.Count(c => c.EmergencyContact != null),

                ContactTypeUnspecified = g.Count(c => c.ContactType == null),
                PreferredChannelUnspecified = g.Count(c => c.PreferredChannel == null),
                CountryUnspecified = g.Count(c => c.CountryId == null),
            })
            .FirstOrDefaultAsync(cancellationToken);

        // One grouped aggregate per axis. No index would help any of them: an aggregate with no WHERE reads every
        // row whatever is indexed, which is why this change adds none.
        var byContactType = await CountByAsync(c => c.ContactType != null, c => c.ContactType!, cancellationToken);
        var byPreferredChannel = await CountByAsync(
            c => c.PreferredChannel != null, c => c.PreferredChannel!, cancellationToken);

        // Country is a partition here — one per contact — where the partner statistics tally it. Same concept,
        // different cardinality; the response prefixes carry the difference. The presence predicate now does
        // real work: a contact with no country is excluded from the partition and counted instead in the
        // CountryUnspecified scalar above.
        var byCountry = await CountByAsync(c => c.CountryId != null, c => c.CountryId!.Value, cancellationToken);

        // The tally groups across the link table. No DISTINCT: ContactLanguages is keyed on the composite
        // (ContactId, LanguageId), so a contact cannot be linked twice to one language and a plain count of link
        // rows is a count of contacts.
        var withLanguage = await _dbContext.Contacts
            .SelectMany(c => c.Languages.Select(l => l.LanguageId))
            .GroupBy(id => id)
            .Select(g => new { Value = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Value, x => x.Count, cancellationToken);

        return new ContactStatisticCounts(
            scalars?.Total ?? 0,
            scalars?.Active ?? 0,
            scalars?.LinkedToPartner ?? 0,
            scalars?.PrimaryForPartner ?? 0,
            scalars?.WhatsappReachable ?? 0,
            scalars?.EmergencyContactOnFile ?? 0,
            byContactType,
            byPreferredChannel,
            byCountry,
            withLanguage,
            scalars?.ContactTypeUnspecified ?? 0,
            scalars?.PreferredChannelUnspecified ?? 0,
            scalars?.CountryUnspecified ?? 0);
    }

    /// <summary>One partition over the contacts that HAVE the value: <paramref name="present"/> filters the
    /// absent ones out before grouping, because a null key cannot go into a dictionary and the generic
    /// constraint below refuses to try. The absences are counted separately, as scalars, in the same single
    /// scan as the other conditional counts.</summary>
    private Task<Dictionary<TKey, int>> CountByAsync<TKey>(
        Expression<Func<Contact, bool>> present,
        Expression<Func<Contact, TKey>> axis,
        CancellationToken cancellationToken)
        where TKey : notnull =>
        _dbContext.Contacts
            .Where(present)
            .GroupBy(axis)
            .Select(g => new { Value = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Value, x => x.Count, cancellationToken);
}
