using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Specifications;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Exercises the two task catalogues against real Postgres: the existence and by-ids lookups the task write and
/// read paths will rely on, the unique-name index that backstops the handlers' skip-existing logic, and the
/// active-only list filter.
/// <para>
/// The index is a plain unique index, so it is <em>case-sensitive</em> — same as every other catalogue here.
/// Case-insensitive uniqueness is the application layer's job (the by-names specification lower-cases both
/// sides); the index only backstops an exact duplicate. The tests below pin both halves of that split.
/// </para>
/// </summary>
public sealed class TaskCataloguePersistenceTests : IAsyncLifetime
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

    // ── TaskType ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task TaskType_ExistsAsync_answers_for_a_single_id()
    {
        Guid callId;

        await using (var context = CreateContext())
        {
            var call = TaskType.Create("Call");
            context.TaskTypes.Add(call);
            await context.SaveChangesAsync();
            callId = call.Id;
        }

        await using (var context = CreateContext())
        {
            var repository = new TaskTypeRepository(context);

            Assert.True(await repository.ExistsAsync(callId, CancellationToken.None));
            Assert.False(await repository.ExistsAsync(Guid.NewGuid(), CancellationToken.None));
        }
    }

    [Fact]
    public async Task TaskType_name_is_unique_at_the_database()
    {
        await using var context = CreateContext();
        context.TaskTypes.Add(TaskType.Create("Meeting"));
        await context.SaveChangesAsync();

        context.TaskTypes.Add(TaskType.Create("Meeting"));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    /// <summary>Case-insensitive uniqueness is enforced by the handler, not the index: the by-names lookup the
    /// bulk create partitions on lower-cases both sides, so a case-differing name is found as existing and
    /// never reaches the database.</summary>
    [Fact]
    public async Task TaskType_by_names_matches_case_insensitively()
    {
        await using (var context = CreateContext())
        {
            context.TaskTypes.Add(TaskType.Create("Review"));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new TaskTypeRepository(context);

            var found = await repository.ListAsync(
                new TaskTypesByNamesSpecification(["REVIEW"]), CancellationToken.None);

            Assert.Equal(["Review"], found.Select(t => t.Name));
        }
    }

    [Fact]
    public async Task TaskType_list_active_only_excludes_retired_types()
    {
        await using (var context = CreateContext())
        {
            var active = TaskType.Create("To-do");
            var retired = TaskType.Create("Legacy");
            retired.Deactivate();
            context.TaskTypes.AddRange(active, retired);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new TaskTypeRepository(context);

            var activeOnly = await repository.ListAsync(
                new TaskTypesListSpecification(activeOnly: true), CancellationToken.None);
            Assert.Equal(["To-do"], activeOnly.Select(t => t.Name));

            var all = await repository.ListAsync(
                new TaskTypesListSpecification(activeOnly: null), CancellationToken.None);
            Assert.Equal(["Legacy", "To-do"], all.Select(t => t.Name));
        }
    }

    // ── Tag ───────────────────────────────────────────────────────────────────

    /// <summary>A record carries many tags, so the by-ids lookup is the shape both the write path (verify every
    /// referenced id exists) and the read path (name a page's tags) need. It resolves a set in one query and
    /// does not filter by active — a record already carrying a retired tag must still read back with its name.</summary>
    [Fact]
    public async Task Tag_ListByIdsAsync_resolves_a_set_including_retired_tags()
    {
        Guid followUpId;
        Guid retiredId;

        await using (var context = CreateContext())
        {
            var followUp = Tag.Create("Follow-up");
            var retired = Tag.Create("Legacy");
            retired.Deactivate();
            context.Tags.AddRange(followUp, retired);
            await context.SaveChangesAsync();
            followUpId = followUp.Id;
            retiredId = retired.Id;
        }

        await using (var context = CreateContext())
        {
            var repository = new TagRepository(context);

            var found = await repository.ListByIdsAsync([followUpId, retiredId], CancellationToken.None);

            Assert.Equal(["Follow-up", "Legacy"], found.Select(t => t.Name).Order());
            Assert.Empty(await repository.ListByIdsAsync([], CancellationToken.None));
        }
    }

    [Fact]
    public async Task Tag_name_is_unique_at_the_database()
    {
        await using var context = CreateContext();
        context.Tags.Add(Tag.Create("Urgent review"));
        await context.SaveChangesAsync();

        context.Tags.Add(Tag.Create("Urgent review"));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    /// <summary>The same application-layer split as TaskType: the handler's by-names lookup is what makes
    /// uniqueness case-insensitive.</summary>
    [Fact]
    public async Task Tag_by_names_matches_case_insensitively()
    {
        await using (var context = CreateContext())
        {
            context.Tags.Add(Tag.Create("Follow-up"));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new TagRepository(context);

            var found = await repository.ListAsync(
                new TagsByNamesSpecification(["FOLLOW-UP"]), CancellationToken.None);

            Assert.Equal(["Follow-up"], found.Select(t => t.Name));
        }
    }

    [Fact]
    public async Task Tag_list_active_only_excludes_retired_tags()
    {
        await using (var context = CreateContext())
        {
            var active = Tag.Create("Follow-up");
            var retired = Tag.Create("Legacy");
            retired.Deactivate();
            context.Tags.AddRange(active, retired);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new TagRepository(context);

            var activeOnly = await repository.ListAsync(
                new TagsListSpecification(activeOnly: true), CancellationToken.None);
            Assert.Equal(["Follow-up"], activeOnly.Select(t => t.Name));

            var all = await repository.ListAsync(
                new TagsListSpecification(activeOnly: null), CancellationToken.None);
            Assert.Equal(["Follow-up", "Legacy"], all.Select(t => t.Name));
        }
    }
}
