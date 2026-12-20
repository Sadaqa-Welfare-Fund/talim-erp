using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Application.Features.Partners.Commands.SetPartnerPrimaryContact;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The layer that was missing while a primary-contact write returned a partner whose primary contradicted the
/// write. The defect is the ordering between staging a contact change and querying it back: a mocked resolver has
/// no ordering to get wrong, so the unit suites reported success while `POST /primary-contact` answered `null` on
/// the first set, the replaced contact on a switch, and the unmarked contact on a clear.
/// <para>
/// A **real handler** against a **real repository** against **real Postgres**, asserting the **response** — not
/// only the committed state, which was always correct and is why the bug survived.
/// </para>
/// </summary>
public sealed class PartnerPrimaryContactResponsePersistenceTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private Guid _partnerId, _countryId, _cityId;
    private Guid _contactA, _contactB;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
        await SeedAsync();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    private async Task SeedAsync()
    {
        await using var context = CreateContext();
        var country = Country.Create("Freedonia", TestCatalogueCode.Next());
        var ngo = PartnerType.Create("NGO");
        context.Countries.Add(country);
        context.PartnerTypes.Add(ngo);
        await context.SaveChangesAsync();
        _countryId = country.Id;
        _cityId = await ContactTestData.SeedCityAsync(context, country.Id, "Nairobi");

        var partner = PartnerTestData.ValidPartner(country.Id, _cityId, ngo.Id, "Acme Relief", Now);
        context.Partners.Add(partner);
        await context.SaveChangesAsync();
        _partnerId = partner.Id;

        // Two contacts already linked to the partner, neither primary yet.
        var a = ContactTestData.ValidContact(country.Id, _cityId, "Amina Yusuf");
        var b = ContactTestData.ValidContact(country.Id, _cityId, "Brian Otieno");
        a.LinkToPartner(partner.Id, Now);
        b.LinkToPartner(partner.Id, Now);
        context.Contacts.AddRange(a, b);
        await context.SaveChangesAsync();
        (_contactA, _contactB) = (a.Id, b.Id);
    }

    /// <summary>The real resolver against the real catalogues — nothing stubbed. It no longer holds a contact
    /// repository; the handler supplies the primary contact.</summary>
    private static IPartnerCatalogueNameResolver Names(SrmDbContext c) =>
        new PartnerCatalogueNameResolver(
            new CountryRepository(c), new CityRepository(c), new LanguageRepository(c), new ContactRepository(c),
            new ProgramAreaRepository(c), new RedFlagRepository(c), new PartnerTypeRepository(c),
            new NoUserNames(), new TagRepository(c));

    private static SetPartnerPrimaryContactCommandHandler Handler(SrmDbContext c) =>
        new(new PartnerRepository(c), new ContactRepository(c), TimeProvider.System, Names(c));

    /// <summary><c>EfRepository.SaveChangesAsync</c> only stages; `TransactionBehavior` owns the flush, which the
    /// handler does not run when driven directly. Call it where committed state is asserted — but the response
    /// itself is built before any flush, which is exactly where the bug lived.</summary>
    private static Task SaveAsync(SrmDbContext c) => c.SaveChangesAsync();

    private async Task<Guid?> StoredPrimaryAsync()
    {
        await using var context = CreateContext();
        return await context.Contacts
            .Where(x => x.PrimaryForPartnerId == _partnerId)
            .Select(x => (Guid?)x.Id)
            .SingleOrDefaultAsync();
    }

    // 4.2 — the reported bug. Before the fix the response carried null while the state committed correctly.
    [Fact]
    public async Task SettingTheFirstPrimary_ResponseCarriesTheContact()
    {
        await using var context = CreateContext();

        var result = await Handler(context)
            .Handle(new SetPartnerPrimaryContactCommand(_partnerId, _contactA), CancellationToken.None);
        await SaveAsync(context);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value.PrimaryContact);
        Assert.Equal(_contactA, result.Value.PrimaryContact!.Id);
        Assert.Equal("Amina Yusuf", result.Value.PrimaryContact.Name);
        Assert.Equal(_contactA, await StoredPrimaryAsync());
    }

    // 4.3 — switching. Before the fix the response carried A (the tracked instance the query read back), not B.
    [Fact]
    public async Task Switching_ResponseCarriesTheNewContact_NotTheReplaced()
    {
        await using (var first = CreateContext())
        {
            await Handler(first).Handle(
                new SetPartnerPrimaryContactCommand(_partnerId, _contactA), CancellationToken.None);
            await SaveAsync(first);
        }

        await using var context = CreateContext();
        var result = await Handler(context)
            .Handle(new SetPartnerPrimaryContactCommand(_partnerId, _contactB), CancellationToken.None);
        await SaveAsync(context);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value.PrimaryContact);
        Assert.Equal(_contactB, result.Value.PrimaryContact!.Id);
        Assert.NotEqual(_contactA, result.Value.PrimaryContact.Id);
        Assert.Equal(_contactB, await StoredPrimaryAsync());
    }

    // 4.4 — clearing. Before the fix the response carried the just-unmarked contact.
    [Fact]
    public async Task Clearing_ResponseCarriesNull()
    {
        await using (var first = CreateContext())
        {
            await Handler(first).Handle(
                new SetPartnerPrimaryContactCommand(_partnerId, _contactA), CancellationToken.None);
            await SaveAsync(first);
        }

        await using var context = CreateContext();
        var result = await Handler(context)
            .Handle(new SetPartnerPrimaryContactCommand(_partnerId, null), CancellationToken.None);
        await SaveAsync(context);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.PrimaryContact);
        Assert.Null(await StoredPrimaryAsync());
    }

    // 4.5 — the no-op. Correct today, and must stay correct: naming the current primary returns it, changing nothing.
    [Fact]
    public async Task NamingTheCurrentPrimary_ResponseCarriesIt_NothingChanges()
    {
        await using (var first = CreateContext())
        {
            await Handler(first).Handle(
                new SetPartnerPrimaryContactCommand(_partnerId, _contactA), CancellationToken.None);
            await SaveAsync(first);
        }

        await using var context = CreateContext();
        var result = await Handler(context)
            .Handle(new SetPartnerPrimaryContactCommand(_partnerId, _contactA), CancellationToken.None);
        await SaveAsync(context);

        Assert.True(result.IsSuccess);
        Assert.Equal(_contactA, result.Value.PrimaryContact!.Id);
        Assert.Equal(_contactA, await StoredPrimaryAsync());
    }

    // 4.6 — the returned contact's country resolves by name, the union a post-hoc WithPrimaryContact would break.
    [Fact]
    public async Task Setting_TheReturnedContactsCountryResolvesByName()
    {
        await using var context = CreateContext();

        var result = await Handler(context)
            .Handle(new SetPartnerPrimaryContactCommand(_partnerId, _contactA), CancellationToken.None);
        await SaveAsync(context);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value.PrimaryContact!.Country);
        Assert.Equal(_countryId.ToString(), result.Value.PrimaryContact.Country.Id);
        Assert.Equal("Freedonia", result.Value.PrimaryContact.Country.Name);
    }
}
