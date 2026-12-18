using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Domain.Tasks.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Proves the TaskItem mapping against real Postgres: the round-trip, the SmartEnums stored by name, the
/// TaskTags join table, the foreign keys behind every reference, and the list specification's SQL translation —
/// which is the half the in-memory spec tests cannot reach.
/// </summary>
public sealed class TaskPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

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

    private static async Task<Guid> SeedTaskTypeAsync(SrmDbContext context)
    {
        var type = TaskType.Create($"Call-{Guid.NewGuid():N}");
        context.TaskTypes.Add(type);
        await context.SaveChangesAsync();
        return type.Id;
    }

    private static async Task<Guid> SeedTagAsync(SrmDbContext context)
    {
        var tag = Tag.Create($"Follow-up-{Guid.NewGuid():N}");
        context.Tags.Add(tag);
        await context.SaveChangesAsync();
        return tag.Id;
    }

    /// <summary>
    /// A task must name exactly one owner, and the owner FK is <c>Restrict</c>, so the partner has to be a row
    /// that already exists — it is a required argument rather than an optional one for that reason. Nothing in
    /// this suite is about which owner it is, so every fixture passes a seeded partner.
    /// </summary>
    private static async Task<Guid> SeedPartnerAsync(SrmDbContext context)
    {
        var country = Country.Create($"Kenya-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var countryCity = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var type = PartnerType.Create($"NGO-{Guid.NewGuid():N}");
        context.Countries.Add(country);
        context.Cities.Add(countryCity);
        context.PartnerTypes.Add(type);
        await context.SaveChangesAsync();

        var partner = PartnerTestData.ValidPartner(country.Id, countryCity.Id, type.Id, $"Acme-{Guid.NewGuid():N}");
        context.Partners.Add(partner);
        await context.SaveChangesAsync();
        return partner.Id;
    }

    private static TaskItem NewTask(Guid taskTypeId, Guid partnerId, DateTimeOffset? dueAt = null) =>
        TaskItem.Create(
            "Review partner application", dueAt ?? Now.AddDays(1), Now, taskTypeId, Guid.NewGuid(),
            TaskItemPriority.High, description: "Some context", partnerId: partnerId);

    // ── Round trip ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Task_round_trips_with_its_tags()
    {
        Guid taskId;
        Guid firstTag;
        Guid secondTag;

        await using (var context = CreateContext())
        {
            var typeId = await SeedTaskTypeAsync(context);
            var partnerId = await SeedPartnerAsync(context);
            firstTag = await SeedTagAsync(context);
            secondTag = await SeedTagAsync(context);

            var task = NewTask(typeId, partnerId);
            task.SetTags([firstTag, secondTag]);
            context.Tasks.Add(task);
            await context.SaveChangesAsync();
            taskId = task.Id;
        }

        await using (var context = CreateContext())
        {
            var loaded = await new TaskRepository(context).GetWithTagsAsync(taskId, CancellationToken.None);

            Assert.NotNull(loaded);
            Assert.Equal("Review partner application", loaded.Title);
            Assert.Equal("Some context", loaded.Description);
            Assert.Equal(TaskItemStatus.Pending, loaded.Status);
            Assert.Equal(TaskItemPriority.High, loaded.Priority);
            // Both sides ordered: a task's tags are a set, so the link rows come back in no guaranteed order.
            Assert.Equal(new[] { firstTag, secondTag }.Order(), loaded.TagIds.Order());
        }
        // The audit columns are not asserted here: this context is built straight from
        // DbContextOptionsBuilder, so AuditableEntityInterceptor — attached at the composition root — never
        // runs. Its stamping is the SharedKernel's own test.
    }

    /// <summary>The plain key lookup returns the root alone — which is exactly why the repository exposes a
    /// separate tag-loading read, and why a full-replace write must use it.</summary>
    [Fact]
    public async Task GetByIdAsync_returns_the_root_without_its_tags()
    {
        Guid taskId;

        await using (var context = CreateContext())
        {
            var typeId = await SeedTaskTypeAsync(context);
            var partnerId = await SeedPartnerAsync(context);
            var tagId = await SeedTagAsync(context);
            var task = NewTask(typeId, partnerId);
            task.SetTags([tagId]);
            context.Tasks.Add(task);
            await context.SaveChangesAsync();
            taskId = task.Id;
        }

        await using (var context = CreateContext())
        {
            var repository = new TaskRepository(context);

            Assert.Empty((await repository.GetByIdAsync(taskId, CancellationToken.None))!.Tags);
            Assert.Single((await repository.GetWithTagsAsync(taskId, CancellationToken.None))!.Tags);
        }
    }

    // ── Tag links ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task SetTags_replaces_the_link_rows()
    {
        Guid taskId;
        Guid secondTag;

        await using (var context = CreateContext())
        {
            var typeId = await SeedTaskTypeAsync(context);
            var partnerId = await SeedPartnerAsync(context);
            var firstTag = await SeedTagAsync(context);
            secondTag = await SeedTagAsync(context);

            var task = NewTask(typeId, partnerId);
            task.SetTags([firstTag]);
            context.Tasks.Add(task);
            await context.SaveChangesAsync();
            taskId = task.Id;
        }

        await using (var context = CreateContext())
        {
            var repository = new TaskRepository(context);
            var task = await repository.GetWithTagsAsync(taskId, CancellationToken.None);
            task!.SetTags([secondTag]);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var task = await new TaskRepository(context).GetWithTagsAsync(taskId, CancellationToken.None);

            Assert.Equal([secondTag], task!.TagIds);
        }
    }

    [Fact]
    public async Task Deleting_a_task_removes_its_tag_links_and_leaves_the_tags()
    {
        Guid taskId;
        Guid tagId;

        await using (var context = CreateContext())
        {
            var typeId = await SeedTaskTypeAsync(context);
            var partnerId = await SeedPartnerAsync(context);
            tagId = await SeedTagAsync(context);
            var task = NewTask(typeId, partnerId);
            task.SetTags([tagId]);
            context.Tasks.Add(task);
            await context.SaveChangesAsync();
            taskId = task.Id;
        }

        await using (var context = CreateContext())
        {
            var task = await new TaskRepository(context).GetWithTagsAsync(taskId, CancellationToken.None);
            context.Tasks.Remove(task!);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            Assert.Empty(context.Set<TaskTag>());
            Assert.NotNull(await context.Tags.FindAsync(tagId));
        }
    }

    /// <summary>A tag that is in use cannot be deleted — the join table's FK restricts it, so a retired tag is
    /// deactivated rather than removed. Deleted from a fresh context on purpose: with the link row tracked, EF
    /// severs the association in memory and throws before any SQL is sent, which would prove the change
    /// tracker's behaviour rather than the database's.</summary>
    [Fact]
    public async Task A_tag_in_use_cannot_be_deleted()
    {
        Guid tagId;

        await using (var context = CreateContext())
        {
            var typeId = await SeedTaskTypeAsync(context);
            var partnerId = await SeedPartnerAsync(context);
            tagId = await SeedTagAsync(context);
            var task = NewTask(typeId, partnerId);
            task.SetTags([tagId]);
            context.Tasks.Add(task);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            context.Tags.Remove((await context.Tags.FindAsync(tagId))!);

            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }
    }

    // ── Foreign keys ──────────────────────────────────────────────────────────

    [Fact]
    public async Task An_unknown_task_type_is_refused_by_the_database()
    {
        await using var context = CreateContext();
        context.Tasks.Add(NewTask(Guid.NewGuid(), await SeedPartnerAsync(context)));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task An_unknown_owner_is_refused_by_the_database()
    {
        await using var context = CreateContext();
        var typeId = await SeedTaskTypeAsync(context);
        // A real task type, so the only thing wrong with this row is the owner it names.
        context.Tasks.Add(NewTask(typeId, Guid.NewGuid()));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    /// <summary>
    /// A partner a task references cannot be deleted — the FK restricts it. Worth pinning now that every task
    /// names an owner: the fixtures across this suite were rewritten to supply one, and a <c>Restrict</c>
    /// quietly becoming a <c>Cascade</c> or a <c>SetNull</c> would leave every one of them still passing while
    /// deleting a partner silently took its tasks with it — or left them owning nothing, a state the aggregate
    /// refuses to construct.
    /// <para>
    /// Deleted from a fresh context on purpose: with the task tracked, EF severs the association in memory and
    /// throws <c>InvalidOperationException</c> before any SQL is sent, which would prove the change tracker's
    /// behaviour rather than the database's.
    /// </para>
    /// </summary>
    [Fact]
    public async Task A_partner_with_tasks_cannot_be_deleted()
    {
        Guid partnerId;

        await using (var context = CreateContext())
        {
            var typeId = await SeedTaskTypeAsync(context);
            partnerId = await SeedPartnerAsync(context);
            context.Tasks.Add(NewTask(typeId, partnerId));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            context.Partners.Remove((await context.Partners.FindAsync(partnerId))!);

            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }
    }

    /// <summary>The assignee carries no foreign key — it names a user in another module, so the database has
    /// nothing to check it against. Existence is the write handler's job, through IUserDirectory.</summary>
    [Fact]
    public async Task The_assignee_carries_no_foreign_key()
    {
        await using var context = CreateContext();
        var typeId = await SeedTaskTypeAsync(context);
        var partnerId = await SeedPartnerAsync(context);

        // The owner is a seeded partner because its FK is real; the assignee is an id naming nobody, which is
        // exactly the contrast under test — one reference the database checks, one it does not.
        context.Tasks.Add(TaskItem.Create(
            "Call", Now.AddDays(1), Now, typeId, Guid.NewGuid(), TaskItemPriority.Low, partnerId: partnerId));

        await context.SaveChangesAsync();
        Assert.Equal(1, await context.Tasks.CountAsync());
    }

    // ── The list specification, translated ────────────────────────────────────

    [Fact]
    public async Task The_tag_filter_ANDs_in_SQL()
    {
        Guid first;
        Guid second;

        await using (var context = CreateContext())
        {
            var typeId = await SeedTaskTypeAsync(context);
            var partnerId = await SeedPartnerAsync(context);
            first = await SeedTagAsync(context);
            second = await SeedTagAsync(context);

            var both = NewTask(typeId, partnerId);
            both.SetTags([first, second]);
            var onlyOne = NewTask(typeId, partnerId);
            onlyOne.SetTags([first]);
            context.Tasks.AddRange(both, onlyOne);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new TaskRepository(context);

            var matching = await repository.ListAsync(Spec(tagIds: [first, second]), CancellationToken.None);
            Assert.Single(matching);

            var either = await repository.ListAsync(Spec(tagIds: [first]), CancellationToken.None);
            Assert.Equal(2, either.Count);
        }
    }

    [Fact]
    public async Task The_overdue_filter_translates_and_the_count_reflects_it()
    {
        await using (var context = CreateContext())
        {
            var typeId = await SeedTaskTypeAsync(context);
            var partnerId = await SeedPartnerAsync(context);
            context.Tasks.AddRange(
                NewTask(typeId, partnerId, dueAt: Now.AddDays(-2)),
                NewTask(typeId, partnerId, dueAt: Now.AddDays(-1)),
                NewTask(typeId, partnerId, dueAt: Now.AddDays(5)));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new TaskRepository(context);
            var spec = Spec(overdueOnly: true);

            Assert.Equal(2, (await repository.ListAsync(spec, CancellationToken.None)).Count);

            // CountAsync evaluates criteria-only, so the total describes the same filter as the page rather
            // than the page's size.
            Assert.Equal(2, await repository.CountAsync(spec, CancellationToken.None));
        }
    }

    /// <summary>Settles two things at once: <see cref="TaskItem.Live"/> translates to SQL, and
    /// <c>CountAsync</c> (criteria-only) sees it.</summary>
    [Fact]
    public async Task The_live_filter_translates_and_the_count_reflects_it()
    {
        await using (var context = CreateContext())
        {
            var typeId = await SeedTaskTypeAsync(context);
            var partnerId = await SeedPartnerAsync(context);
            var pending = NewTask(typeId, partnerId);
            var started = NewTask(typeId, partnerId);
            started.Start(Now);
            var completed = NewTask(typeId, partnerId);
            completed.Start(Now);
            completed.Complete(Now);
            var cancelled = NewTask(typeId, partnerId);
            cancelled.Cancel(null, null, Now);
            context.Tasks.AddRange(pending, started, completed, cancelled);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new TaskRepository(context);
            var spec = Spec(liveOnly: true);

            var page = await repository.ListAsync(spec, CancellationToken.None);
            Assert.Equal(2, page.Count);
            Assert.All(page, t => Assert.True(
                t.Status == TaskItemStatus.Pending || t.Status == TaskItemStatus.InProgress));
            Assert.Equal(2, await repository.CountAsync(spec, CancellationToken.None));
        }
    }

    /// <summary>The paged total counts the matches, not the page — the property that makes one specification
    /// serving both queries safe.</summary>
    [Fact]
    public async Task The_total_counts_matches_rather_than_the_page()
    {
        await using (var context = CreateContext())
        {
            var typeId = await SeedTaskTypeAsync(context);
            var partnerId = await SeedPartnerAsync(context);
            for (var i = 1; i <= 5; i++)
            {
                context.Tasks.Add(NewTask(typeId, partnerId, dueAt: Now.AddDays(i)));
            }

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new TaskRepository(context);
            var spec = Spec(pageSize: 2);

            Assert.Equal(2, (await repository.ListAsync(spec, CancellationToken.None)).Count);
            Assert.Equal(5, await repository.CountAsync(spec, CancellationToken.None));
        }
    }

    // The terminal-status exclusions used to live here, reached by writing the Status column directly, because
    // a task had no transition that could get there. `add-task-status-machine` gave it three, so those cases
    // moved to TaskOverdueTests where they belong. What stays here is what is genuinely about persistence: the
    // filters' SQL translation, below and above.

    /// <summary>The two axes are independent in SQL as well as in the domain — a blocked task past its due date
    /// satisfies both filters at once, so combining them narrows rather than empties.</summary>
    [Fact]
    public async Task The_blocked_filter_and_the_overdue_filter_are_independent()
    {
        await using (var context = CreateContext())
        {
            var typeId = await SeedTaskTypeAsync(context);
            var partnerId = await SeedPartnerAsync(context);

            var blockedAndLate = NewTask(typeId, partnerId, dueAt: Now.AddDays(-2));
            blockedAndLate.Block("waiting", Guid.NewGuid(), Now);

            var lateOnly = NewTask(typeId, partnerId, dueAt: Now.AddDays(-1));

            var blockedOnly = NewTask(typeId, partnerId, dueAt: Now.AddDays(5));
            blockedOnly.Block("waiting", Guid.NewGuid(), Now);

            context.Tasks.AddRange(blockedAndLate, lateOnly, blockedOnly);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new TaskRepository(context);

            Assert.Equal(2, (await repository.ListAsync(Spec(isBlocked: true), CancellationToken.None)).Count);
            Assert.Equal(2, (await repository.ListAsync(Spec(overdueOnly: true), CancellationToken.None)).Count);

            // Both at once: the one task that is blocked *and* late. Neither filter excludes the other.
            var both = await repository.ListAsync(Spec(isBlocked: true, overdueOnly: true), CancellationToken.None);
            Assert.Single(both);
            Assert.True(both[0].IsBlocked);
            Assert.True(both[0].IsOverdue(Now));
        }
    }

    /// <summary>
    /// The owner filters fold into one OR predicate through <c>OwnerFilter</c>, which composes expression trees.
    /// <c>TasksListSpecificationTests</c> evaluates in memory, so a fold that could not be translated would pass
    /// there and throw here. This suite is where the SQL is settled.
    /// </summary>
    [Fact]
    public async Task Filtering_by_two_owner_kinds_returns_the_union_from_the_database()
    {
        Guid partnerId;
        Guid contactId;

        await using (var context = CreateContext())
        {
            partnerId = await SeedPartnerAsync(context);
            var typeId = await SeedTaskTypeAsync(context);
            var countryId = await ContactTestData.SeedCountryAsync(context, $"Kenya-{Guid.NewGuid():N}");
            var cityId = await ContactTestData.SeedCityAsync(context, countryId);

            var contact = ContactTestData.ValidContact(countryId, cityId, "Amina Yusuf");
            context.Contacts.Add(contact);
            await context.SaveChangesAsync();
            contactId = contact.Id;

            context.Tasks.Add(TaskItem.Create(
                "On the partner", Now.AddDays(1), Now, typeId, Guid.NewGuid(), TaskItemPriority.High,
                partnerId: partnerId));
            context.Tasks.Add(TaskItem.Create(
                "On the contact", Now.AddDays(2), Now, typeId, Guid.NewGuid(), TaskItemPriority.High,
                contactId: contactId));
            context.Tasks.Add(TaskItem.Create(
                "Elsewhere", Now.AddDays(3), Now, typeId, Guid.NewGuid(), TaskItemPriority.High,
                partnerId: await SeedPartnerAsync(context)));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new TaskRepository(context);
            var spec = OwnerSpec(partnerIds: [partnerId], contactIds: [contactId]);

            var page = await repository.ListAsync(spec, CancellationToken.None);
            var total = await repository.CountAsync(spec, CancellationToken.None);

            // ANDed — what separate Where clauses produce — this is empty for any data, no task having both a
            // partner and a contact.
            Assert.Equal(["On the contact", "On the partner"], page.Select(t => t.Title).Order());
            Assert.Equal(2, total);
        }
    }

    private static TasksListSpecification Spec(
        Guid[]? tagIds = null, bool? isBlocked = null, bool? overdueOnly = null, bool? liveOnly = null,
        int pageNumber = 1, int pageSize = 50) =>
        new(null, null, null, isBlocked, overdueOnly, liveOnly, Now, null, null, null, null, null, null,
            tagIds, null, null, pageNumber, pageSize);

    private static TasksListSpecification OwnerSpec(
        Guid[]? partnerIds = null, Guid[]? contactIds = null, int pageNumber = 1, int pageSize = 50) =>
        new(null, null, null, null, null, null, Now, null, null, partnerIds, null, null, contactIds,
            null, null, null, pageNumber, pageSize);
}
