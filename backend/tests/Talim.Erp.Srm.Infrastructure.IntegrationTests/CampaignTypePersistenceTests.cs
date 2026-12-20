using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Exercises the CampaignType catalogue against real Postgres: the single-id existence check a campaign write
/// relies on, the unique-name index that backstops the handler's skip-existing logic, and the active-only list
/// filter. SmartEnum-free, database-backed reference data — the same shape the other catalogues proved.
/// </summary>
public sealed class CampaignTypePersistenceTests : IAsyncLifetime
{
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

    [Fact]
    public async Task ExistsAsync_answers_for_a_single_campaign_type()
    {
        Guid fundraisingId;

        await using (var context = CreateContext())
        {
            var fundraising = CampaignType.Create("Fundraising", TestCatalogueCode.Next());
            context.CampaignTypes.Add(fundraising);
            await context.SaveChangesAsync();
            fundraisingId = fundraising.Id;
        }

        await using (var context = CreateContext())
        {
            var repository = new CampaignTypeRepository(context);

            Assert.True(await repository.ExistsAsync(fundraisingId, CancellationToken.None));
            Assert.False(await repository.ExistsAsync(Guid.NewGuid(), CancellationToken.None));
        }
    }

    [Fact]
    public async Task Name_is_unique_case_sensitively_at_the_database()
    {
        await using var context = CreateContext();
        context.CampaignTypes.Add(CampaignType.Create("Awareness", TestCatalogueCode.Next()));
        await context.SaveChangesAsync();

        context.CampaignTypes.Add(CampaignType.Create("Awareness", TestCatalogueCode.Next()));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task List_active_only_excludes_retired_types()
    {
        await using (var context = CreateContext())
        {
            var active = CampaignType.Create("Fundraising", TestCatalogueCode.Next());
            var retired = CampaignType.Create("Legacy", TestCatalogueCode.Next());
            retired.Deactivate();
            context.CampaignTypes.AddRange(active, retired);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new CampaignTypeRepository(context);

            var activeOnly = await repository.ListAsync(new CampaignTypesListSpecification(activeOnly: true), CancellationToken.None);
            Assert.Equal(["Fundraising"], activeOnly.Select(t => t.Name));

            var all = await repository.ListAsync(new CampaignTypesListSpecification(activeOnly: null), CancellationToken.None);
            Assert.Equal(["Fundraising", "Legacy"], all.Select(t => t.Name));
        }
    }
}
