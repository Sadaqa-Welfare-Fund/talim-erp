using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Application.Features.Campaigns.Commands.SetCampaignTags;
using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;
using Talim.Erp.Srm.Domain.Campaigns.Specifications;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using CampaignAggregate = Talim.Erp.Srm.Domain.Campaigns.Aggregates.Campaign;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Campaign tags against real EF and Postgres: the by-id load carries them (an edit that loaded none would see
/// every held tag as new), the change probe names a tag-only edit, and the list filter ANDs one EXISTS per tag —
/// page and count alike.
/// </summary>
public sealed class CampaignTagsPersistenceTests : IAsyncLifetime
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

        var type = CampaignType.Create($"Fundraising-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var red = Tag.Create($"Red-{Guid.NewGuid():N}");
        var blue = Tag.Create($"Blue-{Guid.NewGuid():N}");
        var green = Tag.Create($"Green-{Guid.NewGuid():N}");
        context.CampaignTypes.Add(type);
        context.Tags.AddRange(red, blue, green);
        await context.SaveChangesAsync();

        var both = NewCampaign("Both", type.Id);
        both.SetTags([red.Id, blue.Id]);
        var onlyRed = NewCampaign("OnlyRed", type.Id);
        onlyRed.SetTags([red.Id]);
        var none = NewCampaign("None", type.Id);
        context.Campaigns.AddRange(both, onlyRed, none);
        await context.SaveChangesAsync();

        (_both, _onlyRed, _red, _blue, _green) = (both.Id, onlyRed.Id, red.Id, blue.Id, green.Id);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    private static CampaignAggregate NewCampaign(string name, Guid typeId) =>
        CampaignAggregate.Create(name, DateTimeOffset.UnixEpoch, typeId, CampaignPeriod.Create(Mar, Jun));

    private static CampaignsListSpecification Spec(IEnumerable<Guid>? tagIds) =>
        new(null, null, null, null, null, includeArchived: false, 1, 20, tagIds: tagIds);

    [Fact]
    public async Task The_by_id_load_carries_the_tags()
    {
        await using var context = CreateContext();

        var campaign = await new CampaignRepository(context).GetWithTagsAsync(_both, CancellationToken.None);

        Assert.Equal(new[] { _red, _blue }.Order(), campaign!.TagIds.Order());
    }

    [Fact]
    public async Task A_tag_only_edit_is_reported_as_Tags_and_persists()
    {
        await using (var context = CreateContext())
        {
            var campaign = await new CampaignRepository(context).GetWithTagsAsync(_onlyRed, CancellationToken.None);

            campaign!.SetTags([_red, _green]);

            Assert.Equal([nameof(CampaignAggregate.Tags)], new AggregateChangeProbe(context).ModifiedPropertyNames(campaign));
            await context.SaveChangesAsync();
        }

        await using var reread = CreateContext();
        var saved = await new CampaignRepository(reread).GetWithTagsAsync(_onlyRed, CancellationToken.None);
        Assert.Equal(new[] { _red, _green }.Order(), saved!.TagIds.Order());
    }

    [Fact]
    public async Task Re_sending_the_held_tags_changes_nothing()
    {
        await using var context = CreateContext();
        var campaign = await new CampaignRepository(context).GetWithTagsAsync(_both, CancellationToken.None);

        campaign!.SetTags([_blue, _red]);

        Assert.Empty(new AggregateChangeProbe(context).ModifiedPropertyNames(campaign));
    }

    [Fact]
    public async Task The_tags_only_handler_adds_beside_the_held_tags_and_keeps_the_rest()
    {
        // Re-sending the held tags beside a new one is what surfaces an append-instead-of-replace as a duplicate
        // key on save.
        await using (var context = CreateContext())
        {
            var handler = new SetCampaignTagsCommandHandler(
                new CampaignRepository(context), new CampaignCatalogueNameResolver(new CampaignTypeRepository(context), new NoUserNames(), new TagRepository(context)),
                new TagRepository(context), TimeProvider.System, new AggregateChangeProbe(context));

            var result = await handler.Handle(new SetCampaignTagsCommand(_both, [_red, _blue, _green]), CancellationToken.None);
            await context.SaveChangesAsync();

            Assert.Equal(ResultStatus.Ok, result.Status);
            Assert.Equal(3, result.Value.Tags.Count);
        }

        await using var reread = CreateContext();
        var saved = await new CampaignRepository(reread).GetWithTagsAsync(_both, CancellationToken.None);
        Assert.Equal(new[] { _red, _blue, _green }.Order(), saved!.TagIds.Order());
        Assert.Equal("Both", saved.Name);
    }

    [Fact]
    public async Task The_list_filter_ANDs_the_tags_in_page_and_count()
    {
        await using var context = CreateContext();
        var repository = new CampaignRepository(context);

        var red = await repository.ListAsync(Spec([_red]), CancellationToken.None);
        var redAndBlue = await repository.ListAsync(Spec([_red, _blue, _red]), CancellationToken.None);

        Assert.Equal(["Both", "OnlyRed"], red.Select(c => c.Name).Order());
        Assert.Equal(["Both"], redAndBlue.Select(c => c.Name));
        Assert.Equal(1, await repository.CountAsync(Spec([_red, _blue]), CancellationToken.None));
        Assert.Equal(3, await repository.CountAsync(Spec(null), CancellationToken.None));
    }
}
