using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Interceptors;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Common;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Specifications;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The cross-parent read of the five activity logs, against real Postgres.
/// <para>
/// The first thing this proves is that it translates at all: the filters are declared once on
/// <see cref="ActivityFeedFilter"/> as expressions over <c>IActivityLogEntry</c>, so every predicate reaches EF
/// as a member access on an <em>interface</em> rather than on the mapped entity. That is the kind of thing
/// AGENTS asks to be proven with a test rather than assumed — if EF could not translate it, the shared filter
/// would have to be five copies instead of one, and nothing about the code would say so until runtime.
/// </para>
/// <para>
/// The logs carry no foreign key to their parent — by design, an append-only trail referencing an id — so these
/// tests seed rows directly against invented parent ids and need no aggregate fixtures.
/// </para>
/// </summary>
public sealed class ActivityLogFeedPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 8, 10, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext(string? actingUserId = null)
    {
        var user = new StubCurrentUser(actingUserId);
        var clock = new FixedClock(Now);

        return new SrmDbContext(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql(_db.GetConnectionString())
            .AddInterceptors(new SoftDeleteInterceptor(user, clock), new AuditableEntityInterceptor(user, clock))
            .Options);
    }

    // ── Translation and cross-parent reach ───────────────────────────────────

    [Fact]
    public async Task The_read_returns_rows_from_several_parents()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var third = Guid.NewGuid();

        await using (var context = CreateContext())
        {
            context.PartnerActivityLogs.AddRange(
                PartnerActivityLog.Create(first, "Created", "Partner created.", Now),
                PartnerActivityLog.Create(second, "Activated", "Partner activated.", Now.AddMinutes(1)),
                PartnerActivityLog.Create(third, "Suspended", "Partner suspended.", Now.AddMinutes(2)));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var rows = await new PartnerActivityLogRepository(context)
                .ListRecentAsync(ActivityFeedFilter.None, take: 20, CancellationToken.None);

            Assert.Equal(["Suspended", "Activated", "Created"], rows.Select(r => r.Action));
            Assert.Equal([third, second, first], rows.Select(r => r.PartnerId));
        }
    }

    /// <summary>Every log answers the same call — the property a composing caller depends on, and the one a
    /// per-log divergence would break silently.</summary>
    [Fact]
    public async Task Every_log_answers_the_same_cross_parent_call()
    {
        await using (var context = CreateContext())
        {
            context.PartnerActivityLogs.Add(PartnerActivityLog.Create(Guid.NewGuid(), "Created", "p", Now));
            // The contact log is mapped by configuration without a DbSet property, unlike the other four.
            context.Set<ContactActivityLog>().Add(ContactActivityLog.Create(Guid.NewGuid(), "Created", "c", Now));
            context.CampaignActivityLogs.Add(CampaignActivityLog.Create(Guid.NewGuid(), "Created", "ca", Now));
            context.ProjectActivityLogs.Add(ProjectActivityLog.Create(Guid.NewGuid(), "Created", "pr", Now));
            context.TaskActivityLogs.Add(TaskActivityLog.Create(Guid.NewGuid(), "Created", "t", Now));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var filter = ActivityFeedFilter.None;

            Assert.Single(await new PartnerActivityLogRepository(context).ListRecentAsync(filter, 20, default));
            Assert.Single(await new ContactActivityLogRepository(context).ListRecentAsync(filter, 20, default));
            Assert.Single(await new CampaignActivityLogRepository(context).ListRecentAsync(filter, 20, default));
            Assert.Single(await new ProjectActivityLogRepository(context).ListRecentAsync(filter, 20, default));
            Assert.Single(await new TaskActivityLogRepository(context).ListRecentAsync(filter, 20, default));

            Assert.Equal(1, await new PartnerActivityLogRepository(context).CountRecentAsync(filter, default));
            Assert.Equal(1, await new ContactActivityLogRepository(context).CountRecentAsync(filter, default));
            Assert.Equal(1, await new CampaignActivityLogRepository(context).CountRecentAsync(filter, default));
            Assert.Equal(1, await new ProjectActivityLogRepository(context).CountRecentAsync(filter, default));
            Assert.Equal(1, await new TaskActivityLogRepository(context).CountRecentAsync(filter, default));
        }
    }

    // ── The bound ────────────────────────────────────────────────────────────

    [Fact]
    public async Task The_read_is_bounded_by_the_requested_count()
    {
        var partnerId = Guid.NewGuid();

        await using (var context = CreateContext())
        {
            for (var i = 0; i < 50; i++)
            {
                context.PartnerActivityLogs.Add(
                    PartnerActivityLog.Create(partnerId, "Created", $"row {i}", Now.AddMinutes(i)));
            }

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var rows = await new PartnerActivityLogRepository(context)
                .ListRecentAsync(ActivityFeedFilter.None, take: 20, CancellationToken.None);

            Assert.Equal(20, rows.Count);
            Assert.Equal("row 49", rows[0].Description);
            Assert.Equal("row 30", rows[^1].Description);
        }
    }

    [Fact]
    public async Task A_log_with_fewer_rows_than_asked_for_returns_what_it_has()
    {
        await using (var context = CreateContext())
        {
            context.PartnerActivityLogs.AddRange(
                PartnerActivityLog.Create(Guid.NewGuid(), "Created", "a", Now),
                PartnerActivityLog.Create(Guid.NewGuid(), "Created", "b", Now.AddMinutes(1)),
                PartnerActivityLog.Create(Guid.NewGuid(), "Created", "c", Now.AddMinutes(2)));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var rows = await new PartnerActivityLogRepository(context)
                .ListRecentAsync(ActivityFeedFilter.None, take: 20, CancellationToken.None);

            Assert.Equal(3, rows.Count);
        }
    }

    // ── Ordering ─────────────────────────────────────────────────────────────

    /// <summary>Rows written in one transaction share an <c>OccurredOnUtc</c> exactly. Without the id tiebreak
    /// their relative order is undefined, and a merged, offset-paged feed can show one row on two pages while
    /// another never appears.</summary>
    [Fact]
    public async Task Rows_sharing_a_timestamp_come_back_in_a_stable_order()
    {
        await using (var context = CreateContext())
        {
            for (var i = 0; i < 10; i++)
            {
                context.PartnerActivityLogs.Add(
                    PartnerActivityLog.Create(Guid.NewGuid(), "Created", $"row {i}", Now));
            }

            await context.SaveChangesAsync();
        }

        await using var read = CreateContext();
        var repository = new PartnerActivityLogRepository(read);

        var first = await repository.ListRecentAsync(ActivityFeedFilter.None, 10, CancellationToken.None);
        var second = await repository.ListRecentAsync(ActivityFeedFilter.None, 10, CancellationToken.None);

        Assert.Equal(first.Select(r => r.Id), second.Select(r => r.Id));
        Assert.Equal(first.Select(r => r.Id).OrderByDescending(id => id), first.Select(r => r.Id));
    }

    // ── Filters ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task The_occurrence_window_bounds_the_result()
    {
        await using (var context = CreateContext())
        {
            context.PartnerActivityLogs.AddRange(
                PartnerActivityLog.Create(Guid.NewGuid(), "Created", "before", Now.AddDays(-2)),
                PartnerActivityLog.Create(Guid.NewGuid(), "Created", "inside", Now),
                PartnerActivityLog.Create(Guid.NewGuid(), "Created", "after", Now.AddDays(2)));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var filter = new ActivityFeedFilter(From: Now.AddDays(-1), To: Now.AddDays(1));

            var rows = await new PartnerActivityLogRepository(context)
                .ListRecentAsync(filter, take: 20, CancellationToken.None);

            Assert.Equal("inside", Assert.Single(rows).Description);
            Assert.Equal(1, await new PartnerActivityLogRepository(context).CountRecentAsync(filter, default));
        }
    }

    [Fact]
    public async Task The_actor_filter_selects_by_the_audit_stamp()
    {
        var mine = Guid.NewGuid();
        var theirs = Guid.NewGuid();

        await using (var context = CreateContext(mine.ToString()))
        {
            context.PartnerActivityLogs.Add(PartnerActivityLog.Create(Guid.NewGuid(), "Created", "mine", Now));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(theirs.ToString()))
        {
            context.PartnerActivityLogs.Add(PartnerActivityLog.Create(Guid.NewGuid(), "Created", "theirs", Now));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var rows = await new PartnerActivityLogRepository(context)
                .ListRecentAsync(new ActivityFeedFilter(ActorUserId: mine), take: 20, CancellationToken.None);

            Assert.Equal("mine", Assert.Single(rows).Description);
        }
    }

    [Fact]
    public async Task The_action_filter_selects_by_the_action_code()
    {
        await using (var context = CreateContext())
        {
            context.PartnerActivityLogs.AddRange(
                PartnerActivityLog.Create(Guid.NewGuid(), "Created", "a", Now),
                PartnerActivityLog.Create(Guid.NewGuid(), "ProfileUpdated", "b", Now.AddMinutes(1)),
                PartnerActivityLog.Create(Guid.NewGuid(), "ProfileUpdated", "c", Now.AddMinutes(2)));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var rows = await new PartnerActivityLogRepository(context)
                .ListRecentAsync(new ActivityFeedFilter(Action: "ProfileUpdated"), 20, CancellationToken.None);

            Assert.Equal(2, rows.Count);
            Assert.All(rows, r => Assert.Equal("ProfileUpdated", r.Action));
        }
    }

    /// <summary>The rule the whole filter design turns on: narrowing happens in the database, before the bound.
    /// Filtering a bounded fetch would answer "the most recent rows, of which some match" — so a log whose
    /// recent rows all fall outside the window would report nothing while holding matching rows just below the
    /// cut.</summary>
    [Fact]
    public async Task Recent_non_matching_rows_do_not_hide_older_matching_ones()
    {
        await using (var context = CreateContext())
        {
            // Twenty recent rows outside the window…
            for (var i = 0; i < 20; i++)
            {
                context.PartnerActivityLogs.Add(
                    PartnerActivityLog.Create(Guid.NewGuid(), "Created", $"recent {i}", Now.AddDays(10 + i)));
            }

            // …and one older row inside it.
            context.PartnerActivityLogs.Add(
                PartnerActivityLog.Create(Guid.NewGuid(), "Created", "older but matching", Now));

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var filter = new ActivityFeedFilter(From: Now.AddDays(-1), To: Now.AddDays(1));

            var rows = await new PartnerActivityLogRepository(context)
                .ListRecentAsync(filter, take: 5, CancellationToken.None);

            Assert.Equal("older but matching", Assert.Single(rows).Description);
        }
    }

    [Fact]
    public async Task An_absent_filter_narrows_nothing()
    {
        await using (var context = CreateContext())
        {
            context.PartnerActivityLogs.AddRange(
                PartnerActivityLog.Create(Guid.NewGuid(), "Created", "a", Now),
                PartnerActivityLog.Create(Guid.NewGuid(), "Activated", "b", Now.AddMinutes(1)));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var rows = await new PartnerActivityLogRepository(context)
                .ListRecentAsync(ActivityFeedFilter.None, take: 20, CancellationToken.None);

            Assert.Equal(2, rows.Count);
        }
    }

    // ── The count ────────────────────────────────────────────────────────────

    [Fact]
    public async Task The_count_ignores_the_row_bound_and_honours_the_filters()
    {
        await using (var context = CreateContext())
        {
            for (var i = 0; i < 50; i++)
            {
                context.PartnerActivityLogs.Add(PartnerActivityLog.Create(
                    Guid.NewGuid(), i < 30 ? "Created" : "Activated", $"row {i}", Now.AddMinutes(i)));
            }

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new PartnerActivityLogRepository(context);

            // Bounded to twenty rows; the count still reports every matching row.
            var page = await repository.ListRecentAsync(ActivityFeedFilter.None, 20, CancellationToken.None);
            Assert.Equal(20, page.Count);
            Assert.Equal(50, await repository.CountRecentAsync(ActivityFeedFilter.None, default));

            Assert.Equal(
                30, await repository.CountRecentAsync(new ActivityFeedFilter(Action: "Created"), default));
        }
    }

    // ── The per-parent read is untouched ─────────────────────────────────────

    [Fact]
    public async Task The_per_parent_read_still_returns_only_its_own_parent()
    {
        var mine = Guid.NewGuid();

        await using (var context = CreateContext())
        {
            context.PartnerActivityLogs.AddRange(
                PartnerActivityLog.Create(mine, "Created", "mine", Now),
                PartnerActivityLog.Create(Guid.NewGuid(), "Created", "theirs", Now.AddMinutes(1)));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new PartnerActivityLogRepository(context);
            var spec = new PartnerActivityByPartnerIdSpecification(mine, pageNumber: 1, pageSize: 20);

            var rows = await repository.ListAsync(spec, CancellationToken.None);

            Assert.Equal("mine", Assert.Single(rows).Description);
            Assert.Equal(1, await repository.CountAsync(spec, CancellationToken.None));
        }
    }

    // ── The index ────────────────────────────────────────────────────────────

    /// <summary>
    /// The ordering comes off the index, not a sort of the whole table. Asserted against the planner rather than
    /// assumed from the migration: the index exists is one claim, the query uses it is another, and only the
    /// second one is what the read was added for.
    /// <para>
    /// Five thousand rows and an <c>ANALYZE</c> first, because a planner choosing between a scan and an index on
    /// an empty table tells you nothing — on a handful of rows a sequential scan genuinely is cheaper, and the
    /// test would be asserting the wrong thing while passing.
    /// </para>
    /// </summary>
    [Fact]
    public async Task The_cross_parent_ordering_is_served_by_the_index()
    {
        await using var context = CreateContext();

        for (var i = 0; i < 5_000; i++)
        {
            context.PartnerActivityLogs.Add(
                PartnerActivityLog.Create(Guid.NewGuid(), "Created", $"row {i}", Now.AddSeconds(i)));
        }

        await context.SaveChangesAsync();
        await context.Database.ExecuteSqlRawAsync("ANALYZE \"PartnerActivityLogs\";");

        var plan = new List<string>();
        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                EXPLAIN SELECT * FROM "PartnerActivityLogs"
                ORDER BY "OccurredOnUtc" DESC, "Id" DESC
                LIMIT 20;
                """;

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                plan.Add(reader.GetString(0));
            }
        }

        var explained = string.Join('\n', plan);

        Assert.Contains("IX_PartnerActivityLogs_OccurredOnUtc_Id", explained, StringComparison.Ordinal);
        Assert.DoesNotContain("Seq Scan", explained, StringComparison.Ordinal);
    }

    private sealed class StubCurrentUser(string? userId) : ICurrentUserProvider
    {
        public string? UserId => userId;
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
