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
/// The repository's grouped status count against real Postgres: it covers every campaign, counts archived ones
/// rather than hiding them the way the list does by default, and counts a deleted campaign nowhere — Campaign is
/// audited, not soft-deletable, so `Remove` takes the row out and there is no filter involved.
/// </summary>
public sealed class CampaignStatisticsPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Mar = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Jun = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _fundraising;
    private Guid _awareness;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var fundraising = CampaignType.Create("Fundraising", TestCatalogueCode.Next());
        var awareness = CampaignType.Create("Awareness", TestCatalogueCode.Next());
        context.CampaignTypes.AddRange(fundraising, awareness);
        await context.SaveChangesAsync();

        _fundraising = fundraising.Id;
        _awareness = awareness.Id;
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    [Fact]
    public async Task Counts_every_status_including_archived()
    {
        await using (var context = CreateContext())
        {
            var archived = CampaignAggregate.Create("Gone", Now, _fundraising, CampaignPeriod.Create(Mar, Jun));
            archived.Archive(Now);

            context.Campaigns.AddRange(
                CampaignAggregate.Create("Draft One", Now, _fundraising, CampaignPeriod.Create(Mar, Jun)),
                CampaignAggregate.Create("Live", Now, _awareness, CampaignPeriod.Create(Mar, Jun), CampaignStatus.Active),
                archived);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var counts = await new CampaignRepository(context).CountByStatusAsync(CancellationToken.None);

            Assert.Equal(1, counts[CampaignStatus.Draft]);
            Assert.Equal(1, counts[CampaignStatus.Active]);
            // The list hides archived campaigns by default; the statistics count them, so a client can derive
            // any narrower total by subtraction.
            Assert.Equal(1, counts[CampaignStatus.Archived]);
            Assert.Equal(3, counts.Values.Sum());
        }
    }

    [Fact]
    public async Task The_total_matches_the_unfiltered_list_count()
    {
        await using (var context = CreateContext())
        {
            var archived = CampaignAggregate.Create("Winter Archive", Now, _fundraising, CampaignPeriod.Create(Mar, Jun));
            archived.Archive(Now);

            context.Campaigns.AddRange(
                CampaignAggregate.Create("Winter Appeal", Now, _fundraising, CampaignPeriod.Create(Mar, Jun)),
                CampaignAggregate.Create("Winter Drive", Now, _awareness, CampaignPeriod.Create(Mar, Jun), CampaignStatus.Active),
                CampaignAggregate.Create("Summer Appeal", Now, _fundraising, CampaignPeriod.Create(Mar, Jun)),
                archived);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new CampaignRepository(context);

            var statistics = await repository.CountByStatusAsync(CancellationToken.None);

            // The list needs includeArchived=true to describe the same set — which is the whole point of the
            // statistics counting archived rows: the two totals are reconcilable, and this is the test that
            // notices if they stop being.
            var listed = await repository.CountAsync(
                new CampaignsListSpecification(null, null, null, null, null, includeArchived: true, 1, 20),
                CancellationToken.None);

            Assert.Equal(listed, statistics.Values.Sum());
            Assert.Equal(4, statistics.Values.Sum());
        }
    }

    [Fact]
    public async Task Deleted_campaigns_are_not_counted()
    {
        await using (var context = CreateContext())
        {
            var doomed = CampaignAggregate.Create("Doomed", Now, _fundraising, CampaignPeriod.Create(Mar, Jun));
            context.Campaigns.Add(doomed);
            await context.SaveChangesAsync();

            context.Campaigns.Remove(doomed);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var counts = await new CampaignRepository(context).CountByStatusAsync(CancellationToken.None);

            Assert.Empty(counts);
        }
    }
}
