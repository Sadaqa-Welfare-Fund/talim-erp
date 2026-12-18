using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.CreateContact;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.SetContactActive;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.SetContactTags;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.UpdateContact;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;
using Talim.Erp.Srm.Application.Features.Contacts.Queries.GetContact;
using Talim.Erp.Srm.Application.Features.Contacts.Queries.ListContacts;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// **Real handlers** against **real repositories** against **real Postgres** — nothing mocked.
/// <para>
/// This is the layer whose absence let the partner's catalogue links break unnoticed for the whole life of
/// that feature. A handler test with a mocked repository cannot express "the repository returned an unloaded
/// collection", because the repository is what it replaced; and a persistence test that loads the links by
/// hand performs the exact step production omits. Only this composition can see the trap.
/// </para>
/// </summary>
public sealed class ContactHandlerPersistenceTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _kenya, _nairobi, _somalia, _swahili, _arabic, _partnerId;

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
        var kenya = Country.Create("Freedonia", TestCatalogueCode.Next());
        var kenyaCity = City.Create(kenya.Id, $"City-{Guid.NewGuid():N}");
        var somalia = Country.Create("Somaliland", TestCatalogueCode.Next());
        var somaliaCity = City.Create(somalia.Id, $"City-{Guid.NewGuid():N}");
        var swahili = Language.Create("Dothraki");
        var arabic = Language.Create("Klingon");
        var ngo = PartnerType.Create("NGO");
        context.Countries.AddRange(kenya, somalia);
        context.Cities.AddRange(kenyaCity, somaliaCity);
        context.Languages.AddRange(swahili, arabic);
        context.PartnerTypes.Add(ngo);
        await context.SaveChangesAsync();

        var nairobi = await ContactTestData.SeedCityAsync(context, kenya.Id, "Nairobi");

        var partner = PartnerTestData.ValidPartner(kenya.Id, nairobi, ngo.Id, "Acme Relief");
        context.Partners.Add(partner);
        await context.SaveChangesAsync();

        (_kenya, _nairobi, _somalia, _swahili, _arabic, _partnerId) =
            (kenya.Id, nairobi, somalia.Id, swahili.Id, arabic.Id, partner.Id);
    }

    private static ContactCatalogueNameResolver Resolver(SrmDbContext context) =>
        new(new CountryRepository(context), new CityRepository(context), new LanguageRepository(context),
            new PartnerRepository(context), new TagRepository(context));

    /// <summary>`EfRepository.SaveChangesAsync` is a no-op — it only stages; `TransactionBehavior` owns the real
    /// save, and these tests call handlers directly rather than through the pipeline. A test that skips this
    /// asserts on nothing.</summary>
    private static Task SaveAsync(SrmDbContext context) => context.SaveChangesAsync();

    // One valid entry, wrapped in the batch envelope the create shape requires. Most tests here submit just
    // this one entry, so the result carries exactly one dto — `Assert.Single` unwraps it, the same convention
    // `PartnerAssessmentRatingHandlerTests` already uses for its own batch. `A_batch_with_one_bad_entry_writes_
    // nothing`, below, is the one that actually exercises more than one.
    private CreateContactItem ValidItem(string name = "Amina Yusuf") => new(
        name,
        ContactType: ContactType.Primary.Name,
        Email: "amina@acme.org",
        Phone: "+254700000000",
        CountryId: _kenya,
        CityId: _nairobi,
        LanguageIds: [_swahili, _arabic],
        PartnerId: _partnerId);

    private CreateContactCommand ValidCreate(string name = "Amina Yusuf") => new([ValidItem(name)]);

    private async Task<Guid> CreateAsync(string name = "Amina Yusuf")
    {
        await using var context = CreateContext();
        var handler = new CreateContactCommandHandler(
            new ContactRepository(context),
            new CountryRepository(context),
            new CityRepository(context),
            new LanguageRepository(context),
            new PartnerRepository(context),
            TimeProvider.System,
            Resolver(context),
            new TagRepository(context));

        var result = await handler.Handle(ValidCreate(name), CancellationToken.None);
        Assert.Equal(ResultStatus.Ok, result.Status);
        await SaveAsync(context);
        return Assert.Single(result.Value).Id;
    }

    [Fact]
    public async Task Create_PersistsAndReturnsTheContactWithItsReferences()
    {
        await using var context = CreateContext();
        var handler = new CreateContactCommandHandler(
            new ContactRepository(context),
            new CountryRepository(context),
            new CityRepository(context),
            new LanguageRepository(context),
            new PartnerRepository(context),
            TimeProvider.System,
            Resolver(context),
            new TagRepository(context));

        var result = await handler.Handle(ValidCreate(), CancellationToken.None);
        await SaveAsync(context);

        Assert.Equal(ResultStatus.Ok, result.Status);
        var dto = Assert.Single(result.Value);
        Assert.Equal(2, dto.Languages.Count);
        Assert.NotNull(dto.Country);
        Assert.Equal("Freedonia", dto.Country.Name);
        // The partner link is a reference like any other: id plus the name, resolved against the real table.
        Assert.Equal(_partnerId, dto.Partner!.Id);
        Assert.Equal("Acme Relief", dto.Partner.Name);
        // The references come back named, not as bare ids a client would have to decode.
        Assert.Contains(dto.Languages, l => l.Name == "Dothraki");

        // …and it is actually in the database, not merely in the response.
        await using var verify = CreateContext();
        var stored = await new ContactRepository(verify)
            .GetWithReferencesAsync(dto.Id, CancellationToken.None);
        Assert.Equal(2, stored!.LanguageIds.Count);
    }

    [Fact]
    public async Task Create_UnknownCountry_IsAValidationFailure_NotADatabaseError()
    {
        await using var context = CreateContext();
        var handler = new CreateContactCommandHandler(
            new ContactRepository(context),
            new CountryRepository(context),
            new CityRepository(context),
            new LanguageRepository(context),
            new PartnerRepository(context),
            TimeProvider.System,
            Resolver(context),
            new TagRepository(context));

        var result = await handler.Handle(
            new CreateContactCommand([ValidItem() with { CountryId = Guid.NewGuid() }]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        // Indexed against the entry's position now that reference validation is a batch-wide, not per-contact,
        // pass — "Contacts[0]." is the position a single-item batch always occupies.
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Contacts[0].CountryId");
    }

    [Fact]
    public async Task Create_UnknownPartner_IsAValidationFailure()
    {
        await using var context = CreateContext();
        var handler = new CreateContactCommandHandler(
            new ContactRepository(context),
            new CountryRepository(context),
            new CityRepository(context),
            new LanguageRepository(context),
            new PartnerRepository(context),
            TimeProvider.System,
            Resolver(context),
            new TagRepository(context));

        var result = await handler.Handle(
            new CreateContactCommand([ValidItem() with { PartnerId = Guid.NewGuid() }]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Contacts[0].PartnerId");
    }

    [Fact]
    public async Task Create_UnknownLanguage_IsAValidationFailure()
    {
        await using var context = CreateContext();
        var handler = new CreateContactCommandHandler(
            new ContactRepository(context),
            new CountryRepository(context),
            new CityRepository(context),
            new LanguageRepository(context),
            new PartnerRepository(context),
            TimeProvider.System,
            Resolver(context),
            new TagRepository(context));

        var result = await handler.Handle(
            new CreateContactCommand([ValidItem() with { LanguageIds = [_swahili, Guid.NewGuid()] }]),
            CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Contacts[0].LanguageIds");
    }

    [Fact]
    public async Task A_batch_with_one_bad_entry_writes_nothing()
    {
        // The unit test proves the repository is never asked. This proves the database agrees — a handler that
        // staged two contacts and then returned Invalid would still leave them for TransactionBehavior to
        // commit if the pipeline were ever wired differently.
        await using var context = CreateContext();
        var handler = new CreateContactCommandHandler(
            new ContactRepository(context),
            new CountryRepository(context),
            new CityRepository(context),
            new LanguageRepository(context),
            new PartnerRepository(context),
            TimeProvider.System,
            Resolver(context),
            new TagRepository(context));

        var result = await handler.Handle(
            new CreateContactCommand([
                ValidItem("Amina"),
                ValidItem("Bilal") with { Email = "bilal@acme.org", CountryId = Guid.NewGuid() },
            ]),
            CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        await SaveAsync(context);

        context.ChangeTracker.Clear();
        Assert.Empty(await context.Contacts.Where(c => c.Name == "Amina" || c.Name == "Bilal").ToListAsync());
    }

    [Fact]
    public async Task Get_ReturnsTheContactWithItsReferences()
    {
        var id = await CreateAsync("Gettable");

        await using var context = CreateContext();
        var handler = new GetContactQueryHandler(new ContactRepository(context), Resolver(context));

        var result = await handler.Handle(new GetContactQuery(id), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        // An empty set here would mean "references nothing" — indistinguishable from "was not loaded", which
        // is the bug this whole test class exists for.
        Assert.Equal(2, result.Value.Languages.Count);
    }

    [Fact]
    public async Task Get_UnknownId_IsNotFound()
    {
        await using var context = CreateContext();
        var handler = new GetContactQueryHandler(new ContactRepository(context), Resolver(context));

        var result = await handler.Handle(new GetContactQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Update_TouchingNoLanguages_ReturnsAndKeepsThem()
    {
        var id = await CreateAsync("Editable");

        await using (var context = CreateContext())
        {
            var handler = new UpdateContactCommandHandler(
                new ContactRepository(context),
                new CountryRepository(context),
                new CityRepository(context),
                new LanguageRepository(context),
                new PartnerRepository(context),
                Resolver(context), TimeProvider.System, new AggregateChangeProbe(context), new TagRepository(context));

            var result = await handler.Handle(
                new UpdateContactCommand(
                    id,
                    "Editable Renamed",
                    ContactChannel.Email.Name,
                    ContactType: ContactType.Finance.Name,
                    Email: "amina@acme.org",
                    Phone: "+254700000000",
                    CountryId: _kenya,
                    CityId: _nairobi,
                    LanguageIds: [_swahili, _arabic],
                    PartnerId: _partnerId),
                CancellationToken.None);

            await SaveAsync(context);

            Assert.Equal(ResultStatus.Ok, result.Status);
            Assert.Equal(2, result.Value.Languages.Count);
        }

        await using (var context = CreateContext())
        {
            var read = await new ContactRepository(context)
                .GetWithReferencesAsync(id, CancellationToken.None);

            Assert.Equal("Editable Renamed", read!.Name);
            Assert.Equal(2, read.LanguageIds.Count);
        }
    }

    [Fact]
    public async Task Update_ReplacesLanguages_WithoutDuplicateKeyError()
    {
        var id = await CreateAsync("Replacer");

        await using var context = CreateContext();
        var handler = new UpdateContactCommandHandler(
            new ContactRepository(context),
            new CountryRepository(context),
            new CityRepository(context),
            new LanguageRepository(context),
            new PartnerRepository(context),
            Resolver(context), TimeProvider.System, new AggregateChangeProbe(context), new TagRepository(context));

        // Re-supplying one of the existing links is what surfaces an append-instead-of-replace as a duplicate
        // key, and dropping the other is what surfaces a write that never cleared.
        var result = await handler.Handle(
            new UpdateContactCommand(
                id,
                "Replacer",
                ContactChannel.Email.Name,
                ContactType: ContactType.Primary.Name,
                Email: "amina@acme.org",
                Phone: "+254700000000",
                CountryId: _kenya,
                CityId: _nairobi,
                LanguageIds: [_swahili]),
            CancellationToken.None);

        // The save is where an append-instead-of-replace surfaces as a duplicate key.
        await SaveAsync(context);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal("Dothraki", Assert.Single(result.Value.Languages).Name);

        await using var verify = CreateContext();
        var stored = await new ContactRepository(verify).GetWithReferencesAsync(id, CancellationToken.None);
        Assert.Equal(_swahili, Assert.Single(stored!.LanguageIds));
    }

    [Fact]
    public async Task Update_UnknownId_IsNotFound()
    {
        await using var context = CreateContext();
        var handler = new UpdateContactCommandHandler(
            new ContactRepository(context),
            new CountryRepository(context),
            new CityRepository(context),
            new LanguageRepository(context),
            new PartnerRepository(context),
            Resolver(context), TimeProvider.System, new AggregateChangeProbe(context), new TagRepository(context));

        var result = await handler.Handle(
            new UpdateContactCommand(
                Guid.NewGuid(), "Ghost", ContactChannel.Email.Name,
                ContactType: ContactType.Primary.Name, Email: "a@b.org", Phone: "+254700000000",
                CountryId: _kenya, CityId: _nairobi),
            CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task SetActive_MovesTheContact_AndReturnsItsReferences()
    {
        var id = await CreateAsync("Transitions");

        await using var context = CreateContext();
        var handler = new SetContactActiveCommandHandler(new ContactRepository(context), Resolver(context), TimeProvider.System);

        var result = await handler.Handle(
            new SetContactActiveCommand(id, IsActive: false), CancellationToken.None);
        await SaveAsync(context);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.False(result.Value.IsActive);
        // The set-active endpoint writes no references, but it returns the whole contact and must return it truthfully.
        Assert.Equal(2, result.Value.Languages.Count);

        await using var verify = CreateContext();
        var stored = await verify.Contacts.SingleAsync(c => c.Id == id);
        Assert.False(stored.IsActive);
    }

    [Fact]
    public async Task SetTags_ReplacesTheSet_AndKeepsEveryOtherField()
    {
        var id = await CreateAsync("Tagged");
        Guid donor, media;
        await using (var seed = CreateContext())
        {
            var a = Tag.Create("Donor");
            var b = Tag.Create("Media");
            seed.Tags.AddRange(a, b);
            await seed.SaveChangesAsync();
            (donor, media) = (a.Id, b.Id);
        }

        // Twice: the second call re-supplies the held tag, which is what surfaces an append-instead-of-replace
        // as a duplicate key on save.
        foreach (var tagIds in new[] { new[] { donor }, new[] { donor, media } })
        {
            await using var context = CreateContext();
            var handler = new SetContactTagsCommandHandler(
                new ContactRepository(context), Resolver(context), new TagRepository(context),
                TimeProvider.System, new AggregateChangeProbe(context));

            var result = await handler.Handle(new SetContactTagsCommand(id, tagIds), CancellationToken.None);
            await SaveAsync(context);

            Assert.Equal(ResultStatus.Ok, result.Status);
            Assert.Equal(tagIds.Length, result.Value.Tags.Count);
        }

        await using var verify = CreateContext();
        var stored = await new ContactRepository(verify).GetWithReferencesAsync(id, CancellationToken.None);
        Assert.Equal(new[] { donor, media }.Order(), stored!.TagIds.Order());
        Assert.Equal("Tagged", stored.Name);
        Assert.Equal(2, stored.LanguageIds.Count);
        Assert.Equal(_partnerId, stored.PartnerId);
    }

    [Fact]
    public async Task List_ReturnsAPageWithResolvedCountryNames()
    {
        await CreateAsync("Lister One");
        await CreateAsync("Lister Two");

        await using var context = CreateContext();
        var handler = new ListContactsQueryHandler(new ContactRepository(context), Resolver(context));

        var result = await handler.Handle(new ListContactsQuery(Search: "Lister"), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(2, result.Value.TotalCount);
        Assert.All(result.Value.Items, i =>
        {
            Assert.NotNull(i.Country);
            Assert.Equal("Freedonia", i.Country.Name);
        });
    }

    [Fact]
    public async Task List_FiltersByIsActive()
    {
        var activeId = await CreateAsync("Active One");
        var inactiveId = await CreateAsync("Inactive One");

        await using (var deactivateContext = CreateContext())
        {
            var repository = new ContactRepository(deactivateContext);
            var contact = await repository.GetWithReferencesAsync(inactiveId, CancellationToken.None);
            contact!.Deactivate(DateTimeOffset.UtcNow);
            await repository.UpdateAsync(contact, CancellationToken.None);
            await SaveAsync(deactivateContext);
        }

        await using var context = CreateContext();
        var handler = new ListContactsQueryHandler(new ContactRepository(context), Resolver(context));

        var activeResult = await handler.Handle(new ListContactsQuery(IsActive: true), CancellationToken.None);
        var inactiveResult = await handler.Handle(new ListContactsQuery(IsActive: false), CancellationToken.None);

        Assert.Contains(activeResult.Value.Items, i => i.Id == activeId);
        Assert.DoesNotContain(activeResult.Value.Items, i => i.Id == inactiveId);
        Assert.Contains(inactiveResult.Value.Items, i => i.Id == inactiveId);
        Assert.DoesNotContain(inactiveResult.Value.Items, i => i.Id == activeId);
    }
}
