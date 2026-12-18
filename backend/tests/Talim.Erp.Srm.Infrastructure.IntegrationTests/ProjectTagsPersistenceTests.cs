using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Application.Features.Projects.Commands.SetProjectTags;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.Specifications;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Project tags against real EF and Postgres: the by-id load carries them (an edit that loaded none would see
/// every held tag as new), the change probe names a tag-only edit, and the list filter ANDs one EXISTS per tag —
/// page and count alike.
/// </summary>
public sealed class ProjectTagsPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Mar = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Jun = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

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

        var projectType = ProjectType.Create($"Relief-{Guid.NewGuid():N}");
        var country = Country.Create($"Freedonia-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var city = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var currency = Currency.Create(TestCatalogueCode.Next(), "US Dollar");
        var campaignType = CampaignType.Create($"Fundraising-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var partnerType = PartnerType.Create($"NGO-{Guid.NewGuid():N}");
        var red = Tag.Create($"Red-{Guid.NewGuid():N}");
        var blue = Tag.Create($"Blue-{Guid.NewGuid():N}");
        var green = Tag.Create($"Green-{Guid.NewGuid():N}");
        context.ProjectTypes.Add(projectType);
        context.Countries.Add(country);
        context.Cities.Add(city);
        context.Currencies.Add(currency);
        context.CampaignTypes.Add(campaignType);
        context.PartnerTypes.Add(partnerType);
        context.Tags.AddRange(red, blue, green);
        await context.SaveChangesAsync();

        var campaign = Campaign.Create("Winter Appeal", Mar, campaignType.Id, CampaignPeriod.Create(Mar, Jun));
        var partner = PartnerTestData.ValidPartner(country.Id, city.Id, partnerType.Id, "Acme Relief");
        context.Campaigns.Add(campaign);
        context.Partners.Add(partner);
        await context.SaveChangesAsync();

        ProjectAggregate New(string title, long seq) => ProjectAggregate.Create(
            title, $"2026-TAG-{seq:00}", 2026, seq, Mar, projectType.Id, campaign.Id, partner.Id, country.Id,
            ProjectPeriod.Create(Mar, Jun), ProjectPriority.Low, currency.Id, 1m);

        var both = New("Both", 1);
        both.SetTags([red.Id, blue.Id]);
        var onlyRed = New("OnlyRed", 2);
        onlyRed.SetTags([red.Id]);
        var none = New("None", 3);
        context.Projects.AddRange(both, onlyRed, none);
        await context.SaveChangesAsync();

        (_both, _onlyRed, _red, _blue, _green) = (both.Id, onlyRed.Id, red.Id, blue.Id, green.Id);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    private static ProjectsListSpecification Spec(IEnumerable<Guid>? tagIds) =>
        new(null, null, null, null, null, null, null, null, null, 1, 20, tagIds: tagIds);

    [Fact]
    public async Task The_by_id_load_carries_the_tags()
    {
        await using var context = CreateContext();

        var project = await new ProjectRepository(context).GetWithTagsAsync(_both, CancellationToken.None);

        Assert.Equal(new[] { _red, _blue }.Order(), project!.TagIds.Order());
    }

    [Fact]
    public async Task A_tag_only_edit_is_reported_as_Tags_and_persists()
    {
        await using (var context = CreateContext())
        {
            var project = await new ProjectRepository(context).GetWithTagsAsync(_onlyRed, CancellationToken.None);

            project!.SetTags([_red, _green]);

            Assert.Equal([nameof(ProjectAggregate.Tags)], new AggregateChangeProbe(context).ModifiedPropertyNames(project));
            await context.SaveChangesAsync();
        }

        await using var reread = CreateContext();
        var saved = await new ProjectRepository(reread).GetWithTagsAsync(_onlyRed, CancellationToken.None);
        Assert.Equal(new[] { _red, _green }.Order(), saved!.TagIds.Order());
    }

    [Fact]
    public async Task Re_sending_the_held_tags_changes_nothing()
    {
        await using var context = CreateContext();
        var project = await new ProjectRepository(context).GetWithTagsAsync(_both, CancellationToken.None);

        project!.SetTags([_blue, _red]);

        Assert.Empty(new AggregateChangeProbe(context).ModifiedPropertyNames(project));
    }

    [Fact]
    public async Task The_tags_only_handler_adds_beside_the_held_tags_and_keeps_the_rest()
    {
        // Re-sending the held tags beside a new one is what surfaces an append-instead-of-replace as a duplicate
        // key on save.
        await using (var context = CreateContext())
        {
            var handler = new SetProjectTagsCommandHandler(
                new ProjectRepository(context), new ProjectCatalogueNameResolver(new ProjectTypeRepository(context), new CountryRepository(context), new CityRepository(context),
                new CurrencyRepository(context), new NoUserNames(), new CampaignRepository(context), new PartnerRepository(context),
                new TagRepository(context)),
                new TagRepository(context), TimeProvider.System, new AggregateChangeProbe(context));

            var result = await handler.Handle(new SetProjectTagsCommand(_both, [_red, _blue, _green]), CancellationToken.None);
            await context.SaveChangesAsync();

            Assert.Equal(ResultStatus.Ok, result.Status);
            Assert.Equal(3, result.Value.Tags.Count);
        }

        await using var reread = CreateContext();
        var saved = await new ProjectRepository(reread).GetWithTagsAsync(_both, CancellationToken.None);
        Assert.Equal(new[] { _red, _blue, _green }.Order(), saved!.TagIds.Order());
        Assert.Equal("Both", saved.Title);
    }

    [Fact]
    public async Task The_list_filter_ANDs_the_tags_in_page_and_count()
    {
        await using var context = CreateContext();
        var repository = new ProjectRepository(context);

        var red = await repository.ListAsync(Spec([_red]), CancellationToken.None);
        var redAndBlue = await repository.ListAsync(Spec([_red, _blue, _red]), CancellationToken.None);

        Assert.Equal(["Both", "OnlyRed"], red.Select(p => p.Title).Order());
        Assert.Equal(["Both"], redAndBlue.Select(p => p.Title));
        Assert.Equal(1, await repository.CountAsync(Spec([_red, _blue]), CancellationToken.None));
        Assert.Equal(3, await repository.CountAsync(Spec(null), CancellationToken.None));
    }
}
