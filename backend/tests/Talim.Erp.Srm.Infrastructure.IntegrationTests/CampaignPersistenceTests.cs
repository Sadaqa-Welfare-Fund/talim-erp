using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Campaigns.Enums;
using Talim.Erp.Srm.Domain.Campaigns.Specifications;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using CampaignAggregate = Talim.Erp.Srm.Domain.Campaigns.Aggregates.Campaign;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Exercises the Campaign aggregate against real Postgres: the period value object round-trips through its two
/// OwnsOne columns (not jsonb), the type foreign key holds, and the list specification's date-overlap, type
/// membership and include-archived filters translate to SQL and count correctly.
/// </summary>
public sealed class CampaignPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Mar = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Jun = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    private async Task<Guid> SeedTypeAsync()
    {
        await using var context = CreateContext();
        var type = CampaignType.Create("Fundraising", TestCatalogueCode.Next());
        context.CampaignTypes.Add(type);
        await context.SaveChangesAsync();
        return type.Id;
    }

    [Fact]
    public async Task Period_round_trips_through_two_scalar_columns()
    {
        var typeId = await SeedTypeAsync();
        Guid campaignId;

        await using (var context = CreateContext())
        {
            var campaign = CampaignAggregate.Create(
                "Winter Appeal", DateTimeOffset.UnixEpoch, typeId, CampaignPeriod.Create(Mar, Jun));
            context.Campaigns.Add(campaign);
            await context.SaveChangesAsync();
            campaignId = campaign.Id;
        }

        await using (var context = CreateContext())
        {
            var repository = new CampaignRepository(context);
            var campaign = await repository.GetByIdAsync(campaignId, CancellationToken.None);

            Assert.NotNull(campaign);
            Assert.Equal(Mar, campaign.Period.StartDate);
            Assert.Equal(Jun, campaign.Period.EndDate);
            Assert.Equal(CampaignStatus.Draft, campaign.Status);
        }
    }

    [Fact]
    public async Task Type_foreign_key_rejects_an_unknown_type()
    {
        await using var context = CreateContext();
        var campaign = CampaignAggregate.Create(
            "Orphan", DateTimeOffset.UnixEpoch, Guid.NewGuid(), CampaignPeriod.Create(Mar, Jun));
        context.Campaigns.Add(campaign);

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task Date_overlap_returns_a_campaign_spanning_the_window()
    {
        var typeId = await SeedTypeAsync();

        await using (var context = CreateContext())
        {
            // Runs Mar–Jun; the window Apr–May sits entirely inside it.
            context.Campaigns.Add(CampaignAggregate.Create(
                "Spanning", DateTimeOffset.UnixEpoch, typeId, CampaignPeriod.Create(Mar, Jun)));
            // Ends before the window opens.
            context.Campaigns.Add(CampaignAggregate.Create(
                "Earlier", DateTimeOffset.UnixEpoch, typeId,
                CampaignPeriod.Create(new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 2, 1, 0, 0, 0, TimeSpan.Zero))));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new CampaignRepository(context);
            var apr = new DateOnly(2026, 4, 1);
            var may = new DateOnly(2026, 5, 1);

            var spec = new CampaignsListSpecification(
                null, null, null, apr, may, includeArchived: false, pageNumber: 1, pageSize: 20);
            var results = await repository.ListAsync(spec, CancellationToken.None);

            Assert.Equal(["Spanning"], results.Select(c => c.Name));
            Assert.Equal(1, await repository.CountAsync(spec, CancellationToken.None));
        }
    }

    [Fact]
    public async Task Type_membership_filter_widens()
    {
        var fundraising = await SeedTypeAsync();
        Guid awareness;
        await using (var context = CreateContext())
        {
            var type = CampaignType.Create("Awareness", TestCatalogueCode.Next());
            context.CampaignTypes.Add(type);
            await context.SaveChangesAsync();
            awareness = type.Id;

            context.Campaigns.Add(CampaignAggregate.Create("A", DateTimeOffset.UnixEpoch, fundraising, CampaignPeriod.Create(Mar, Jun)));
            context.Campaigns.Add(CampaignAggregate.Create("B", DateTimeOffset.UnixEpoch, awareness, CampaignPeriod.Create(Mar, Jun)));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new CampaignRepository(context);
            var spec = new CampaignsListSpecification(
                null, null, [fundraising, awareness], null, null, includeArchived: false, pageNumber: 1, pageSize: 20);

            var results = await repository.ListAsync(spec, CancellationToken.None);
            Assert.Equal(["A", "B"], results.Select(c => c.Name).OrderBy(n => n));
        }
    }

    [Fact]
    public async Task Archived_is_hidden_by_default_and_shown_on_request()
    {
        var typeId = await SeedTypeAsync();

        await using (var context = CreateContext())
        {
            var live = CampaignAggregate.Create("Live", DateTimeOffset.UnixEpoch, typeId, CampaignPeriod.Create(Mar, Jun), CampaignStatus.Active);
            var gone = CampaignAggregate.Create("Gone", DateTimeOffset.UnixEpoch, typeId, CampaignPeriod.Create(Mar, Jun));
            gone.Archive(DateTimeOffset.UnixEpoch);
            context.Campaigns.AddRange(live, gone);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new CampaignRepository(context);

            var hidden = new CampaignsListSpecification(null, null, null, null, null, includeArchived: false, 1, 20);
            Assert.Equal(["Live"], (await repository.ListAsync(hidden, CancellationToken.None)).Select(c => c.Name));

            var shown = new CampaignsListSpecification(null, null, null, null, null, includeArchived: true, 1, 20);
            Assert.Equal(["Gone", "Live"], (await repository.ListAsync(shown, CancellationToken.None)).Select(c => c.Name).OrderBy(n => n));

            // An explicit status=Archived still returns archived rows despite includeArchived=false.
            var explicitArchived = new CampaignsListSpecification(null, CampaignStatus.Archived, null, null, null, includeArchived: false, 1, 20);
            Assert.Equal(["Gone"], (await repository.ListAsync(explicitArchived, CancellationToken.None)).Select(c => c.Name));
        }
    }
}
