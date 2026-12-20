using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Application.Features.Interactions.Queries.GetInteractionActions;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The action catalogue against real Postgres.
/// <para>
/// <strong>That these tests run at all is the proof the DISTINCT is translated.</strong> The projection is
/// <c>.Select(log =&gt; log.Action).Distinct()</c>, and EF Core throws on a query it cannot translate rather than
/// falling back to evaluating it in memory — so a passing read here is a read the database performed. That is
/// what the specification layer could not give: Ardalis 9.3.1 has no <c>Distinct()</c>, and its
/// <c>PostProcessingAction</c> deduplicates after materialising every row.
/// </para>
/// <para>
/// The logs carry no foreign key to their subjects, so these seed rows directly against invented ids.
/// </para>
/// </summary>
public sealed class InteractionActionCataloguePersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Base = new(2026, 8, 10, 12, 0, 0, TimeSpan.Zero);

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

    private static GetInteractionActionsQueryHandler Handler(SrmDbContext context) => new(
        new PartnerActivityLogRepository(context),
        new ContactActivityLogRepository(context),
        new CampaignActivityLogRepository(context),
        new ProjectActivityLogRepository(context),
        new TaskActivityLogRepository(context));

    private async Task<IReadOnlyList<Application.DTOs.InteractionActionDto>> CatalogueAsync()
    {
        await using var context = CreateContext();
        var result = await Handler(context).Handle(new GetInteractionActionsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        return result.Value;
    }

    [Fact]
    public async Task An_empty_database_returns_an_empty_catalogue()
    {
        Assert.Empty(await CatalogueAsync());
    }

    /// <summary>Many rows, few codes: the point of doing the deduplication in the database.</summary>
    [Fact]
    public async Task The_catalogue_returns_the_codes_the_logs_hold_deduplicated()
    {
        await using (var context = CreateContext())
        {
            for (var i = 0; i < 200; i++)
            {
                context.PartnerActivityLogs.Add(PartnerActivityLog.Create(
                    Guid.NewGuid(), i % 2 == 0 ? "Created" : "ProfileUpdated", $"row {i}", Base.AddMinutes(i)));
            }

            context.TaskActivityLogs.Add(TaskActivityLog.Create(Guid.NewGuid(), "Blocked", "t", Base));
            await context.SaveChangesAsync();
        }

        var catalogue = await CatalogueAsync();

        Assert.Equal(["Blocked", "Created", "ProfileUpdated"], catalogue.Select(a => a.Action));
        Assert.Equal(["Partners"], catalogue.Single(a => a.Action == "Created").EntityTypes);
        Assert.Equal(["Tasks"], catalogue.Single(a => a.Action == "Blocked").EntityTypes);
    }

    [Fact]
    public async Task A_code_recorded_by_several_logs_names_every_type_that_records_it()
    {
        await using (var context = CreateContext())
        {
            context.PartnerActivityLogs.Add(PartnerActivityLog.Create(Guid.NewGuid(), "Approved", "p", Base));
            context.ProjectActivityLogs.Add(ProjectActivityLog.Create(Guid.NewGuid(), "Approved", "pr", Base));
            context.Set<ContactActivityLog>().Add(
                ContactActivityLog.Create(Guid.NewGuid(), "Updated", "c", Base));
            context.CampaignActivityLogs.Add(CampaignActivityLog.Create(Guid.NewGuid(), "Activated", "ca", Base));
            await context.SaveChangesAsync();
        }

        var catalogue = await CatalogueAsync();

        Assert.Equal(["Partners", "Projects"], catalogue.Single(a => a.Action == "Approved").EntityTypes);
        Assert.Equal(["Contacts"], catalogue.Single(a => a.Action == "Updated").EntityTypes);
        Assert.Equal(["Campaigns"], catalogue.Single(a => a.Action == "Activated").EntityTypes);
    }

    /// <summary>The catalogue is the vocabulary, not the feed in view. An action last recorded long ago stays
    /// selectable, which is exactly when somebody goes looking for it.</summary>
    [Fact]
    public async Task An_action_recorded_only_long_ago_is_still_offered()
    {
        await using (var context = CreateContext())
        {
            context.PartnerActivityLogs.Add(
                PartnerActivityLog.Create(Guid.NewGuid(), "MouSigned", "ancient", Base.AddYears(-3)));
            context.PartnerActivityLogs.Add(
                PartnerActivityLog.Create(Guid.NewGuid(), "ProfileUpdated", "recent", Base));
            await context.SaveChangesAsync();
        }

        Assert.Equal(["MouSigned", "ProfileUpdated"], (await CatalogueAsync()).Select(a => a.Action));
    }
}
