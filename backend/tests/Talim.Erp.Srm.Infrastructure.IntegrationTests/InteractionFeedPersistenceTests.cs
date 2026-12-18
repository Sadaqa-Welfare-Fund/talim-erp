using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Interceptors;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Features.Interactions.Queries.GetInteractionFeed;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The whole feed end to end: five real log tables, real repositories, the real merge, the real name resolvers,
/// against real Postgres.
/// <para>
/// The handler unit tests prove the merge's arithmetic against mocks. This proves the parts mocks cannot: that
/// five differently-shaped tables really do order against each other, that the total is the sum of five real
/// counts, and that a subject with a record resolves to its name while one without keeps its place with none.
/// </para>
/// </summary>
public sealed class InteractionFeedPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Base = new(2026, 8, 10, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _partnerId;
    private readonly Guid _contactId = Guid.NewGuid();
    private readonly Guid _campaignId = Guid.NewGuid();
    private readonly Guid _projectId = Guid.NewGuid();
    private readonly Guid _taskId = Guid.NewGuid();
    private readonly Guid _actor = Guid.NewGuid();

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        // One real partner, so exactly one entity type on the page resolves to a name and the rest do not —
        // which is the contrast worth asserting. The logs carry no foreign key, so the other four subjects can
        // be invented ids that reference nothing.
        var country = Country.Create($"Kenya-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var city = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var type = PartnerType.Create($"NGO-{Guid.NewGuid():N}");
        context.Countries.Add(country);
        context.Cities.Add(city);
        context.PartnerTypes.Add(type);
        await context.SaveChangesAsync();

        var partner = PartnerTestData.ValidPartner(country.Id, city.Id, type.Id, "Acme Relief");
        context.Partners.Add(partner);
        await context.SaveChangesAsync();
        _partnerId = partner.Id;
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext(string? actingUserId = null)
    {
        var user = new StubCurrentUser(actingUserId);
        var clock = new FixedClock(Base);

        return new SrmDbContext(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql(_db.GetConnectionString())
            .AddInterceptors(new SoftDeleteInterceptor(user, clock), new AuditableEntityInterceptor(user, clock))
            .Options);
    }

    /// <summary>One row in each of the five logs, a minute apart, newest last.</summary>
    private async Task SeedOnePerLogAsync()
    {
        await using var context = CreateContext(_actor.ToString());

        context.PartnerActivityLogs.Add(
            PartnerActivityLog.Create(_partnerId, "ProfileUpdated", "Partner profile updated (Name).", Base));
        context.Set<ContactActivityLog>().Add(
            ContactActivityLog.Create(_contactId, "Updated", "Contact updated (Job Title).", Base.AddMinutes(1)));
        context.CampaignActivityLogs.Add(
            CampaignActivityLog.Create(_campaignId, "Activated", "Campaign activated.", Base.AddMinutes(2)));
        context.ProjectActivityLogs.Add(
            ProjectActivityLog.Create(_projectId, "Completed", "Project completed.", Base.AddMinutes(3)));
        context.TaskActivityLogs.Add(
            TaskActivityLog.Create(_taskId, "Blocked", "Task blocked.", Base.AddMinutes(4)));

        await context.SaveChangesAsync();
    }

    private static GetInteractionFeedQueryHandler Handler(SrmDbContext context)
    {
        var users = new StubUserDirectory();

        return new GetInteractionFeedQueryHandler(
            new PartnerActivityLogRepository(context),
            new ContactActivityLogRepository(context),
            new CampaignActivityLogRepository(context),
            new ProjectActivityLogRepository(context),
            new TaskActivityLogRepository(context),
            new ActivityActorNameResolver(users, NullLogger<ActivityActorNameResolver>.Instance),
            new InteractionEntityNameResolver(
                new PartnerRepository(context),
                new ContactRepository(context),
                new CampaignRepository(context),
                new ProjectRepository(context),
                new TaskRepository(context)));
    }

    [Fact]
    public async Task The_feed_reads_across_all_five_logs_newest_first_with_an_exact_total()
    {
        await SeedOnePerLogAsync();

        await using var context = CreateContext();
        var result = await Handler(context).Handle(new GetInteractionFeedQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(5, result.Value.TotalCount);
        Assert.Equal(
            ["Tasks", "Projects", "Campaigns", "Contacts", "Partners"],
            result.Value.Items.Select(i => i.EntityType));
        Assert.Equal(
            ["Blocked", "Completed", "Activated", "Updated", "ProfileUpdated"],
            result.Value.Items.Select(i => i.Action));
    }

    /// <summary>The subject that has a record reads under its name; the ones that do not keep their place with
    /// none. Losing the record of an act because its subject cannot be named would be an audit trail lying by
    /// omission.</summary>
    [Fact]
    public async Task A_resolvable_subject_is_named_and_an_unresolvable_one_still_appears()
    {
        await SeedOnePerLogAsync();

        await using var context = CreateContext();
        var result = await Handler(context).Handle(new GetInteractionFeedQuery(), CancellationToken.None);

        var partnerItem = Assert.Single(result.Value.Items, i => i.EntityType == "Partners");
        Assert.Equal("Acme Relief", partnerItem.EntityName);
        Assert.Equal(_partnerId, partnerItem.EntityId);

        var taskItem = Assert.Single(result.Value.Items, i => i.EntityType == "Tasks");
        Assert.Null(taskItem.EntityName);
        Assert.Equal(_taskId, taskItem.EntityId);
        Assert.Equal("Task blocked.", taskItem.Description);
    }

    [Fact]
    public async Task The_entity_type_filter_narrows_the_feed_and_the_total()
    {
        await SeedOnePerLogAsync();

        await using var context = CreateContext();
        var result = await Handler(context).Handle(
            new GetInteractionFeedQuery(EntityTypes: [SrmModule.Partners, SrmModule.Tasks]),
            CancellationToken.None);

        Assert.Equal(2, result.Value.TotalCount);
        Assert.Equal(["Tasks", "Partners"], result.Value.Items.Select(i => i.EntityType));
    }

    [Fact]
    public async Task The_occurrence_window_narrows_the_feed_and_the_total()
    {
        await SeedOnePerLogAsync();

        await using var context = CreateContext();
        var result = await Handler(context).Handle(
            new GetInteractionFeedQuery(From: Base.AddMinutes(2), To: Base.AddMinutes(3)),
            CancellationToken.None);

        Assert.Equal(2, result.Value.TotalCount);
        Assert.Equal(["Projects", "Campaigns"], result.Value.Items.Select(i => i.EntityType));
    }

    [Fact]
    public async Task The_actor_filter_returns_that_users_rows_across_every_log()
    {
        await SeedOnePerLogAsync();

        // A second writer, on one log only.
        await using (var other = CreateContext(Guid.NewGuid().ToString()))
        {
            other.TaskActivityLogs.Add(
                TaskActivityLog.Create(Guid.NewGuid(), "Completed", "someone else's task.", Base.AddMinutes(9)));
            await other.SaveChangesAsync();
        }

        await using var context = CreateContext();
        var result = await Handler(context).Handle(
            new GetInteractionFeedQuery(ActorUserId: _actor), CancellationToken.None);

        Assert.Equal(5, result.Value.TotalCount);
        Assert.DoesNotContain(result.Value.Items, i => i.Description == "someone else's task.");
        Assert.All(result.Value.Items, i => Assert.Equal(_actor, i.Actor!.Id));
    }

    /// <summary>Assembling a global page needs the top P×S rows from every log, because a page can be filled
    /// entirely from one. This is the case that returns an empty page if the merge ever pages per log.</summary>
    [Fact]
    public async Task A_page_filled_entirely_from_one_log_is_assembled_correctly()
    {
        await using (var context = CreateContext(_actor.ToString()))
        {
            for (var i = 0; i < 10; i++)
            {
                context.PartnerActivityLogs.Add(PartnerActivityLog.Create(
                    _partnerId, "ProfileUpdated", $"edit {i}", Base.AddMinutes(i)));
            }

            // One much older row in another log, so the feed genuinely spans two tables.
            context.TaskActivityLogs.Add(
                TaskActivityLog.Create(_taskId, "Blocked", "ancient", Base.AddDays(-1)));

            await context.SaveChangesAsync();
        }

        await using var read = CreateContext();
        var result = await Handler(read).Handle(
            new GetInteractionFeedQuery(PageNumber: 2, PageSize: 3), CancellationToken.None);

        // Global rows 4-6: minutes 6, 5, 4 — all from the partner log.
        Assert.Equal(["edit 6", "edit 5", "edit 4"], result.Value.Items.Select(i => i.Description));
        Assert.Equal(11, result.Value.TotalCount);
    }

    [Fact]
    public async Task An_empty_feed_reports_zero_rather_than_failing()
    {
        await using var context = CreateContext();
        var result = await Handler(context).Handle(new GetInteractionFeedQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
        Assert.Equal(0, result.Value.TotalCount);
    }

    private sealed class StubCurrentUser(string? userId) : ICurrentUserProvider
    {
        public string? UserId => userId;
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    /// <summary>Identity lives in another module and another database; the seam is what SRM consumes, so the
    /// seam is what is stubbed. An unmirrored user degrades to its id as its name, which is the documented
    /// behaviour of <c>ActivityActorNames</c> and not this suite's subject.</summary>
    private sealed class StubUserDirectory : IUserDisplayNameDirectory
    {
        public Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesAsync(
            IEnumerable<Guid> localUserIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
    }
}
