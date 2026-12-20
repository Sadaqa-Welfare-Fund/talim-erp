using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Contact tags against real EF and Postgres: the by-id load carries them beside the languages (an edit that
/// loaded none would see every held tag as new), the change probe names a tag-only edit, and the list filter
/// ANDs one EXISTS per tag — page and count alike.
/// </summary>
public sealed class ContactTagsPersistenceTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _both;
    private Guid _onlyRed;
    private Guid _red;
    private Guid _blue;
    private Guid _green;
    private Guid _language;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var country = Country.Create($"Kenya-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var city = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var language = Language.Create($"Swahili-{Guid.NewGuid():N}");
        var red = Tag.Create($"Red-{Guid.NewGuid():N}");
        var blue = Tag.Create($"Blue-{Guid.NewGuid():N}");
        var green = Tag.Create($"Green-{Guid.NewGuid():N}");
        context.Countries.Add(country);
        context.Cities.Add(city);
        context.Languages.Add(language);
        context.Tags.AddRange(red, blue, green);
        await context.SaveChangesAsync();

        var both = ContactTestData.ValidContact(country.Id, city.Id, "Both");
        both.SetLanguages([language.Id]);
        both.SetTags([red.Id, blue.Id]);
        var onlyRed = ContactTestData.ValidContact(country.Id, city.Id, "OnlyRed");
        onlyRed.SetTags([red.Id]);
        var none = ContactTestData.ValidContact(country.Id, city.Id, "None");
        context.Contacts.AddRange(both, onlyRed, none);
        await context.SaveChangesAsync();

        (_both, _onlyRed, _red, _blue, _green, _language) =
            (both.Id, onlyRed.Id, red.Id, blue.Id, green.Id, language.Id);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    private static ContactsListSpecification Spec(IEnumerable<Guid>? tagIds) =>
        new(null, null, null, null, null, null, 1, 20, tagIds: tagIds);

    [Fact]
    public async Task The_by_id_load_carries_the_tags_beside_the_languages()
    {
        await using var context = CreateContext();

        var contact = await new ContactRepository(context).GetWithReferencesAsync(_both, CancellationToken.None);

        Assert.Equal(new[] { _red, _blue }.Order(), contact!.TagIds.Order());
        Assert.Equal([_language], contact.LanguageIds);
    }

    [Fact]
    public async Task A_tag_only_edit_is_reported_as_Tags_and_persists()
    {
        await using (var context = CreateContext())
        {
            var contact = await new ContactRepository(context).GetWithReferencesAsync(_onlyRed, CancellationToken.None);

            contact!.SetTags([_red, _green]);

            Assert.Equal([nameof(ContactAggregate.Tags)], new AggregateChangeProbe(context).ModifiedPropertyNames(contact));
            await context.SaveChangesAsync();
        }

        await using var reread = CreateContext();
        var saved = await new ContactRepository(reread).GetWithReferencesAsync(_onlyRed, CancellationToken.None);
        Assert.Equal(new[] { _red, _green }.Order(), saved!.TagIds.Order());
    }

    [Fact]
    public async Task Re_sending_the_held_tags_changes_nothing()
    {
        await using var context = CreateContext();
        var contact = await new ContactRepository(context).GetWithReferencesAsync(_both, CancellationToken.None);

        contact!.SetTags([_blue, _red]);

        Assert.Empty(new AggregateChangeProbe(context).ModifiedPropertyNames(contact));
    }

    [Fact]
    public async Task The_list_filter_ANDs_the_tags_in_page_and_count()
    {
        await using var context = CreateContext();
        var repository = new ContactRepository(context);

        var red = await repository.ListAsync(Spec([_red]), CancellationToken.None);
        var redAndBlue = await repository.ListAsync(Spec([_red, _blue, _red]), CancellationToken.None);

        Assert.Equal(["Both", "OnlyRed"], red.Select(c => c.Name).Order());
        Assert.Equal(["Both"], redAndBlue.Select(c => c.Name));
        Assert.Equal(1, await repository.CountAsync(Spec([_red, _blue]), CancellationToken.None));
        Assert.Equal(3, await repository.CountAsync(Spec(null), CancellationToken.None));
    }
}
