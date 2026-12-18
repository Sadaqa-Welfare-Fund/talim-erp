using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Proves a partner's languages against real Postgres: they are the distinct union of what its linked, active
/// contacts speak, derived on read and stored nowhere (`partner-spoken-languages`).
/// <para>
/// These run against the database rather than in memory because the derivation <i>is</i> the query — the
/// DISTINCT, the <c>IsActive</c> predicate and the join to <c>ContactLanguages</c> are what implement the rule,
/// and an in-memory test would pass on LINQ that EF cannot translate. The cases that move a contact around are
/// the ones a maintained projection would have got wrong; nothing here handles them explicitly, which is the
/// point — the answer follows the contacts because it is read from them.
/// </para>
/// </summary>
public sealed class PartnerSpokenLanguagesPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _countryId, _cityId, _partnerTypeId, _en, _ar, _sw;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var country = Country.Create("Freedonia", TestCatalogueCode.Next());
        var city = City.Create(country.Id, "Nairobi");
        var partnerType = PartnerType.Create("NGO");
        var en = Language.Create("Elvish");
        var ar = Language.Create("Klingon");
        var sw = Language.Create("Dothraki");
        context.Countries.Add(country);
        context.Cities.Add(city);
        context.PartnerTypes.Add(partnerType);
        context.Languages.AddRange(en, ar, sw);
        await context.SaveChangesAsync();

        (_countryId, _cityId, _partnerTypeId, _en, _ar, _sw) = (country.Id, city.Id, partnerType.Id, en.Id, ar.Id, sw.Id);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    /// <summary>Adds a partner and returns its id. Each test seeds its own so they share the container without
    /// sharing a cast.</summary>
    private async Task<Guid> SeedPartnerAsync(string name)
    {
        await using var context = CreateContext();
        var partner = PartnerTestData.ValidPartner(_countryId, _cityId, _partnerTypeId, name, Now);
        context.Partners.Add(partner);
        await context.SaveChangesAsync();
        return partner.Id;
    }

    /// <summary>Adds a contact speaking the given languages, optionally linked to a partner.</summary>
    private async Task<Guid> SeedContactAsync(
        string name, Guid? partnerId, IEnumerable<Guid> languageIds, bool isActive = true)
    {
        await using var context = CreateContext();
        var contact = ContactTestData.ValidContact(_countryId, _cityId, name, isActive: isActive);
        contact.SetLanguages(languageIds);

        if (partnerId is not null)
        {
            contact.LinkToPartner(partnerId, Now);
        }

        context.Contacts.Add(contact);
        await context.SaveChangesAsync();
        return contact.Id;
    }

    /// <summary>The derivation under test, read the way the resolver reads it.</summary>
    private async Task<IReadOnlyList<Guid>> LanguagesOfAsync(Guid partnerId)
    {
        await using var context = CreateContext();
        return await new ContactRepository(context).ListSpokenLanguageIdsAsync(partnerId, CancellationToken.None);
    }

    /// <summary>Applies a change to a stored contact and saves it.</summary>
    private async Task MutateContactAsync(Guid contactId, Action<Domain.Contacts.Aggregates.Contact> mutate)
    {
        await using var context = CreateContext();
        var contact = await context.Contacts.Include(c => c.Languages).FirstAsync(c => c.Id == contactId);
        mutate(contact);
        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task Languages_AreTheUnionOfTheContacts_EachAppearingOnce()
    {
        var partnerId = await SeedPartnerAsync("Union");
        await SeedContactAsync("Speaks EN", partnerId, [_en]);
        await SeedContactAsync("Speaks AR + EN", partnerId, [_ar, _en]);   // English shared with the first
        await SeedContactAsync("Speaks SW", partnerId, [_sw]);

        var languages = await LanguagesOfAsync(partnerId);

        // Three languages from three people, and the shared one collapsed rather than counted twice. The count
        // is asserted separately from the membership: a set comparison alone would not notice a duplicate.
        Assert.Equal(3, languages.Count);
        Assert.Equal<HashSet<Guid>>([_ar, _en, _sw], [.. languages]);
    }

    [Fact]
    public async Task Unlinking_TheOnlySpeaker_RemovesTheLanguage()
    {
        var partnerId = await SeedPartnerAsync("One Speaker");
        var contactId = await SeedContactAsync("Only Arabic", partnerId, [_ar]);

        Assert.Equal([_ar], await LanguagesOfAsync(partnerId));

        await MutateContactAsync(contactId, c => c.LinkToPartner(null, Now));

        Assert.Empty(await LanguagesOfAsync(partnerId));
    }

    [Fact]
    public async Task Unlinking_OneOfTwoSpeakers_KeepsTheLanguage()
    {
        var partnerId = await SeedPartnerAsync("Two Speakers");
        var firstId = await SeedContactAsync("Arabic A", partnerId, [_ar]);
        await SeedContactAsync("Arabic B", partnerId, [_ar]);

        await MutateContactAsync(firstId, c => c.LinkToPartner(null, Now));

        // Contributed by the one who stayed — the set is a union, not a tally.
        Assert.Equal([_ar], await LanguagesOfAsync(partnerId));
    }

    [Fact]
    public async Task Deactivating_TheOnlySpeaker_RemovesTheLanguage_AndReactivatingRestoresIt()
    {
        var partnerId = await SeedPartnerAsync("Deactivation");
        var contactId = await SeedContactAsync("Only Swahili", partnerId, [_sw]);

        Assert.Equal([_sw], await LanguagesOfAsync(partnerId));

        // An inactive contact is not a member: deactivating removes the language on the same terms as unlinking.
        await MutateContactAsync(contactId, c => c.Deactivate(Now));
        Assert.Empty(await LanguagesOfAsync(partnerId));

        await MutateContactAsync(contactId, c => c.Activate(Now));
        Assert.Equal([_sw], await LanguagesOfAsync(partnerId));
    }

    /// <summary>The case that decided the design. A contact moving between partners changes two partners' sets,
    /// and the existing <c>ContactPartnerLinkChangedDomainEvent</c> carries only the new partner — a maintained
    /// projection would have left the language behind on A. No code here handles the move; the answer follows
    /// because it is derived.</summary>
    [Fact]
    public async Task MovingAContact_MovesItsLanguage_BetweenPartners()
    {
        var aId = await SeedPartnerAsync("Partner A");
        var bId = await SeedPartnerAsync("Partner B");
        var contactId = await SeedContactAsync("A's only Arabic speaker", aId, [_ar]);

        Assert.Equal([_ar], await LanguagesOfAsync(aId));
        Assert.Empty(await LanguagesOfAsync(bId));

        await MutateContactAsync(contactId, c => c.LinkToPartner(bId, Now));

        Assert.Empty(await LanguagesOfAsync(aId));
        Assert.Equal([_ar], await LanguagesOfAsync(bId));
    }

    [Fact]
    public async Task AnUnlinkedContact_ContributesToNoPartner()
    {
        var partnerId = await SeedPartnerAsync("No Claim");
        await SeedContactAsync("Belongs to nobody", null, [_en]);

        Assert.Empty(await LanguagesOfAsync(partnerId));
    }

    [Fact]
    public async Task APartnerWithNoContacts_HasNoLanguages()
    {
        var partnerId = await SeedPartnerAsync("Empty");

        Assert.Empty(await LanguagesOfAsync(partnerId));
    }

    [Fact]
    public async Task APartnerWhoseContactsAreAllInactive_HasNoLanguages()
    {
        var partnerId = await SeedPartnerAsync("All Inactive");
        await SeedContactAsync("Inactive EN", partnerId, [_en], isActive: false);
        await SeedContactAsync("Inactive AR", partnerId, [_ar], isActive: false);

        Assert.Empty(await LanguagesOfAsync(partnerId));
    }

    [Fact]
    public async Task AContactSpeakingNothing_ContributesNothing()
    {
        var partnerId = await SeedPartnerAsync("Silent Contact");
        await SeedContactAsync("Speaks EN", partnerId, [_en]);
        await SeedContactAsync("No languages recorded", partnerId, []);

        Assert.Equal([_en], await LanguagesOfAsync(partnerId));
    }
}
