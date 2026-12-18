using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Application.Features.Partners.Commands.SetPartnerTags;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Partner tags against real EF and Postgres: the by-id load carries them (an edit that loaded none would see
/// every held tag as new), the change probe names a tag-only edit, and the list filter ANDs one EXISTS per tag
/// — page and count alike.
/// </summary>
public sealed class PartnerTagsPersistenceTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _both;
    private Guid _onlyRed;
    private Guid _red;
    private Guid _blue;
    private Guid _green;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var country = Country.Create($"Kenya-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var city = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var partnerType = PartnerType.Create($"NGO-{Guid.NewGuid():N}");
        var red = Tag.Create($"Red-{Guid.NewGuid():N}");
        var blue = Tag.Create($"Blue-{Guid.NewGuid():N}");
        var green = Tag.Create($"Green-{Guid.NewGuid():N}");
        context.Countries.Add(country);
        context.Cities.Add(city);
        context.PartnerTypes.Add(partnerType);
        context.Tags.AddRange(red, blue, green);
        await context.SaveChangesAsync();

        var both = PartnerTestData.ValidPartner(country.Id, city.Id, partnerType.Id, "Both");
        both.SetCountries([country.Id]);
        both.SetTags([red.Id, blue.Id]);
        var onlyRed = PartnerTestData.ValidPartner(country.Id, city.Id, partnerType.Id, "OnlyRed");
        onlyRed.SetTags([red.Id]);
        var none = PartnerTestData.ValidPartner(country.Id, city.Id, partnerType.Id, "None");
        context.Partners.AddRange(both, onlyRed, none);
        await context.SaveChangesAsync();

        (_both, _onlyRed, _red, _blue, _green) = (both.Id, onlyRed.Id, red.Id, blue.Id, green.Id);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    private static PartnersListSpecification Spec(IEnumerable<Guid>? tagIds) =>
        new(null, null, null, null, null, null, null, null, null, null, null, 1, 20, tagIds: tagIds);

    [Fact]
    public async Task The_by_id_load_carries_the_tags_beside_the_other_links()
    {
        await using var context = CreateContext();

        var partner = await new PartnerRepository(context).GetWithReferencesAsync(_both, CancellationToken.None);

        Assert.Equal(new[] { _red, _blue }.Order(), partner!.TagIds.Order());
        Assert.Single(partner.CountryIds);
    }

    [Fact]
    public async Task A_tag_only_edit_is_reported_as_Tags_and_persists()
    {
        await using (var context = CreateContext())
        {
            var partner = await new PartnerRepository(context).GetWithReferencesAsync(_onlyRed, CancellationToken.None);

            partner!.SetTags([_red, _green]);

            Assert.Equal([nameof(PartnerAggregate.Tags)], new AggregateChangeProbe(context).ModifiedPropertyNames(partner));
            await context.SaveChangesAsync();
        }

        await using var reread = CreateContext();
        var saved = await new PartnerRepository(reread).GetWithReferencesAsync(_onlyRed, CancellationToken.None);
        Assert.Equal(new[] { _red, _green }.Order(), saved!.TagIds.Order());
    }

    [Fact]
    public async Task Re_sending_the_held_tags_changes_nothing()
    {
        await using var context = CreateContext();
        var partner = await new PartnerRepository(context).GetWithReferencesAsync(_both, CancellationToken.None);

        partner!.SetTags([_blue, _red]);

        Assert.Empty(new AggregateChangeProbe(context).ModifiedPropertyNames(partner));
    }

    [Fact]
    public async Task The_tags_only_handler_adds_beside_the_held_tags_and_keeps_the_rest()
    {
        // Re-sending the held tags beside a new one is what surfaces an append-instead-of-replace as a duplicate
        // key on save.
        await using (var context = CreateContext())
        {
            var handler = new SetPartnerTagsCommandHandler(
                new PartnerRepository(context), new ContactRepository(context), new PartnerCatalogueNameResolver(
                new CountryRepository(context), new CityRepository(context), new LanguageRepository(context), new ContactRepository(context),
                new ProgramAreaRepository(context), new RedFlagRepository(context), new PartnerTypeRepository(context),
                new NoUserNames(), new TagRepository(context)),
                new TagRepository(context), TimeProvider.System, new AggregateChangeProbe(context));

            var result = await handler.Handle(new SetPartnerTagsCommand(_both, [_red, _blue, _green]), CancellationToken.None);
            await context.SaveChangesAsync();

            Assert.Equal(ResultStatus.Ok, result.Status);
            Assert.Equal(3, result.Value.Tags.Count);
        }

        await using var reread = CreateContext();
        var saved = await new PartnerRepository(reread).GetWithReferencesAsync(_both, CancellationToken.None);
        Assert.Equal(new[] { _red, _blue, _green }.Order(), saved!.TagIds.Order());
        Assert.Equal("Both", saved.Name);
        Assert.Single(saved.CountryIds);
    }

    [Fact]
    public async Task The_list_filter_ANDs_the_tags_in_page_and_count()
    {
        await using var context = CreateContext();
        var repository = new PartnerRepository(context);

        var red = await repository.ListAsync(Spec([_red]), CancellationToken.None);
        var redAndBlue = await repository.ListAsync(Spec([_red, _blue, _red]), CancellationToken.None);

        Assert.Equal(["Both", "OnlyRed"], red.Select(p => p.Name).Order());
        Assert.Equal(["Both"], redAndBlue.Select(p => p.Name));
        Assert.Equal(1, await repository.CountAsync(Spec([_red, _blue]), CancellationToken.None));
        Assert.Equal(3, await repository.CountAsync(Spec(null), CancellationToken.None));
    }
}
