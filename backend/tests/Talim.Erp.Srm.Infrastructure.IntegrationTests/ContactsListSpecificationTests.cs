using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Domain.Contacts.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Proves the contact list filters as **SQL**, against real Postgres.
/// <para>
/// The unit tests prove what the filters mean; only this proves they translate. A predicate over
/// <c>c.Languages</c> passes in memory whatever the mapping says — it is a plain collection there. It reaches
/// the database only if the language collection is mapped through its navigation rather than its backing
/// field, and it is evaluated as SQL only if the id projection is ignored. Both are silent failures: no
/// compiler error, just wrong rows or a client-side evaluation nobody notices.
/// </para>
/// <para>
/// It also pins the asymmetry: language ids AND (a contact speaks many), country ids OR (a contact is in
/// exactly one, so a conjunction would empty every multi-value page).
/// </para>
/// </summary>
public sealed class ContactsListSpecificationTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _kenya;
    private Guid _somalia;
    private Guid _yemen;
    private Guid _swahili;
    private Guid _arabic;
    private Guid _english;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
        await SeedAsync(context);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    private async Task SeedAsync(SrmDbContext context)
    {
        var kenya = Country.Create("Freedonia", TestCatalogueCode.Next());
        var kenyaCity = City.Create(kenya.Id, $"City-{Guid.NewGuid():N}");
        var somalia = Country.Create("Somaliland", TestCatalogueCode.Next());
        var somaliaCity = City.Create(somalia.Id, $"City-{Guid.NewGuid():N}");
        var yemen = Country.Create("Wakanda", TestCatalogueCode.Next());
        var yemenCity = City.Create(yemen.Id, $"City-{Guid.NewGuid():N}");
        context.Countries.AddRange(kenya, somalia, yemen);
        context.Cities.AddRange(kenyaCity, somaliaCity, yemenCity);

        var swahili = Language.Create("Dothraki");
        var arabic = Language.Create("Klingon");
        var english = Language.Create("Elvish");
        context.Languages.AddRange(swahili, arabic, english);
        await context.SaveChangesAsync();

        (_kenya, _somalia, _yemen) = (kenya.Id, somalia.Id, yemen.Id);
        (_swahili, _arabic, _english) = (swahili.Id, arabic.Id, english.Id);

        var nairobi = await ContactTestData.SeedCityAsync(context, _kenya, "Nairobi");
        var mogadishu = await ContactTestData.SeedCityAsync(context, _somalia, "Mogadishu");
        var sanaa = await ContactTestData.SeedCityAsync(context, _yemen, "Sanaa");

        // "Both" speaks Swahili and Arabic and is in Kenya; the others vary one axis each.
        var both = ContactTestData.ValidContact(_kenya, nairobi, "Both");
        both.SetLanguages([_swahili, _arabic]);

        var onlySwahili = ContactTestData.ValidContact(_kenya, nairobi, "OnlySwahili");
        onlySwahili.SetLanguages([_swahili]);

        var somali = ContactTestData.ValidContact(_somalia, mogadishu, "Somali");
        somali.SetLanguages([_swahili, _arabic]);

        var yemeni = ContactTestData.ValidContact(_yemen, sanaa, "Yemeni", ContactType.Finance);
        yemeni.SetLanguages([_english]);

        var inactive = ContactTestData.ValidContact(_kenya, nairobi, "Inactive", isActive: false);

        context.Contacts.AddRange(both, onlySwahili, somali, yemeni, inactive);
        await context.SaveChangesAsync();
    }

    private static ContactsListSpecification Spec(
        string? search = null,
        bool? isActive = null,
        ContactType? contactType = null,
        IEnumerable<Guid>? countryIds = null,
        IEnumerable<Guid>? languageIds = null,
        Guid? partnerId = null,
        int pageNumber = 1,
        int pageSize = 20) =>
        new(search, isActive, contactType, countryIds, languageIds, partnerId, pageNumber, pageSize);

    private async Task<IReadOnlyList<string>> NamesAsync(ContactsListSpecification spec)
    {
        await using var context = CreateContext();
        var repository = new ContactRepository(context);
        var contacts = await repository.ListAsync(spec, CancellationToken.None);
        return contacts.Select(c => c.Name).ToList();
    }

    private async Task<int> CountAsync(ContactsListSpecification spec)
    {
        await using var context = CreateContext();
        var repository = new ContactRepository(context);
        return await repository.CountAsync(spec, CancellationToken.None);
    }

    [Fact]
    public async Task LanguageFilter_TranslatesAndNarrows()
    {
        // The whole point: this predicate reaches the database at all only because the collection is mapped
        // through its navigation.
        var names = await NamesAsync(Spec(languageIds: [_swahili, _arabic]));

        Assert.Equal(["Both", "Somali"], names);
        Assert.DoesNotContain("OnlySwahili", names);
    }

    [Fact]
    public async Task LanguageFilter_SingleId_ReturnsEveryContactReferencingIt()
    {
        var names = await NamesAsync(Spec(languageIds: [_swahili]));

        Assert.Equal(["Both", "OnlySwahili", "Somali"], names);
    }

    [Fact]
    public async Task CountryFilter_Widens()
    {
        var names = await NamesAsync(Spec(countryIds: [_kenya, _somalia]));

        Assert.Contains("Somali", names);
        Assert.Contains("Both", names);
        Assert.DoesNotContain("Yemeni", names);
    }

    [Fact]
    public async Task CountryFilter_MultiValue_IsNotTriviallyEmpty()
    {
        // An AND over a scalar column would make this empty for every multi-value request — a bug that reads
        // as an answer.
        var names = await NamesAsync(Spec(countryIds: [_kenya, _somalia, _yemen]));

        Assert.Equal(5, names.Count);
    }

    [Fact]
    public async Task CountryAndLanguageFilters_Combine()
    {
        var names = await NamesAsync(Spec(countryIds: [_kenya], languageIds: [_swahili, _arabic]));

        Assert.Equal("Both", Assert.Single(names));
    }

    [Fact]
    public async Task Search_IsCaseInsensitive_InSql()
    {
        var names = await NamesAsync(Spec(search: "somali"));

        // "Somali" the contact, not "Somaliland" the country — the search is over the name column.
        Assert.Equal("Somali", Assert.Single(names));
    }

    [Fact]
    public async Task IsActiveFilter_Narrows()
    {
        var names = await NamesAsync(Spec(isActive: false));

        Assert.Equal("Inactive", Assert.Single(names));
    }

    [Fact]
    public async Task ContactTypeFilter_Narrows()
    {
        var names = await NamesAsync(Spec(contactType: ContactType.Finance));

        Assert.Equal("Yemeni", Assert.Single(names));
    }

    [Fact]
    public async Task EmptyIds_AreDropped_NotRejected()
    {
        var names = await NamesAsync(Spec(languageIds: [_swahili, Guid.Empty], countryIds: [_kenya, Guid.Empty]));

        Assert.Equal(["Both", "OnlySwahili"], names);
    }

    [Fact]
    public async Task Results_AreOrderedByName()
    {
        var names = await NamesAsync(Spec());

        Assert.Equal(["Both", "Inactive", "OnlySwahili", "Somali", "Yemeni"], names);
    }

    [Fact]
    public async Task PageWindow_IsApplied()
    {
        var names = await NamesAsync(Spec(pageNumber: 2, pageSize: 2));

        Assert.Equal(["OnlySwahili", "Somali"], names);
    }

    [Fact]
    public async Task Count_ReflectsTheFilter_NotThePage()
    {
        // Same spec drives both: Ardalis CountAsync evaluates criteria-only, so the filter applies and the
        // page window does not.
        var spec = Spec(languageIds: [_swahili], pageNumber: 1, pageSize: 1);

        var names = await NamesAsync(spec);
        var total = await CountAsync(spec);

        Assert.Single(names);
        Assert.Equal(3, total);
    }
}
