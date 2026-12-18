using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Interceptors;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Specifications;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Proves the Note mapping against real Postgres: the round-trip, the foreign key behind the owner reference,
/// the absence of one behind the author, and the halves of the list specification the in-memory tests cannot
/// reach — the ordering and the written-date window, both of which need <c>CreatedOnUtc</c> to have been
/// stamped by the audit interceptor.
/// </summary>
public sealed class NotePersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 7, 29, 12, 0, 0, TimeSpan.Zero);

    /// <summary>The Nth UTC day from <see cref="Now"/>, as the written-date window now takes its bounds.</summary>
    private static DateOnly Day(int offset) => DateOnly.FromDateTime(Now.UtcDateTime).AddDays(offset);

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    /// <summary>The audit interceptor is attached because the list orders by <c>CreatedOnUtc</c> and filters on
    /// it — without the stamp every row would carry the same default and the ordering test would pass on
    /// nothing. The clock is a parameter so a fixture can lay notes out in time deliberately.</summary>
    private SrmDbContext CreateContext(DateTimeOffset? nowUtc = null)
    {
        var user = new StubCurrentUser();
        var clock = new FixedClock(nowUtc ?? Now);

        return new SrmDbContext(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql(_db.GetConnectionString())
            .AddInterceptors(new SoftDeleteInterceptor(user, clock), new AuditableEntityInterceptor(user, clock))
            .Options);
    }

    /// <summary>
    /// A saved task a note can hang off, with the task type its creation requires — and the partner its own
    /// exactly-one-owner rule requires. The partner is not optional scaffolding: a task must name an owner, and
    /// the owner FK is <c>Restrict</c>, so it has to be a row that exists before the task is saved.
    /// </summary>
    private static async Task<Guid> SeedTaskAsync(SrmDbContext context)
    {
        var partnerId = await SeedPartnerAsync(context);

        var type = TaskType.Create($"Call-{Guid.NewGuid():N}");
        context.TaskTypes.Add(type);
        await context.SaveChangesAsync();

        var task = TaskItem.Create(
            "Chase the signed MoU", Now.AddDays(7), Now, type.Id, Guid.NewGuid(), TaskItemPriority.High,
            partnerId: partnerId);
        context.Tasks.Add(task);
        await context.SaveChangesAsync();
        return task.Id;
    }

    /// <summary>
    /// The pair a note write with a follow-up produces: a note recording that one was required, and a task
    /// naming it as its source. Saved in one <c>SaveChangesAsync</c> for the same reason the handler writes
    /// them in one transaction — the task's foreign key names the note, so a save that split them would prove
    /// an ordering the production path never performs.
    /// </summary>
    private static async Task<(Guid NoteId, Guid TaskId)> SeedNoteWithFollowUpAsync(SrmDbContext context)
    {
        var partnerId = await SeedPartnerAsync(context);

        var type = TaskType.Create($"Follow-up-{Guid.NewGuid():N}");
        context.TaskTypes.Add(type);
        await context.SaveChangesAsync();

        var note = Note.Create(
            "Delivery van turned away at the border.", Guid.NewGuid(), partnerId: partnerId,
            isIncident: true, followUpRequired: true);
        var task = TaskItem.Create(
            "Chase the border refusal", Now.AddDays(3), Now, type.Id, Guid.NewGuid(), TaskItemPriority.High,
            partnerId: partnerId, sourceNoteId: note.Id);

        context.Notes.Add(note);
        context.Tasks.Add(task);
        await context.SaveChangesAsync();

        return (note.Id, task.Id);
    }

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

    private static NotesListSpecification Spec(
        string? search = null,
        Guid[]? taskIds = null,
        DateOnly? createdFrom = null,
        DateOnly? createdTo = null,
        int pageNumber = 1,
        int pageSize = 50) =>
        new(search, null, null, null, null, null, taskIds, createdFrom, createdTo, pageNumber, pageSize);

    // ── Round trip ────────────────────────────────────────────────────────────

    [Fact]
    public async Task A_task_owned_note_round_trips_with_its_other_references_absent()
    {
        Guid noteId;
        Guid taskId;

        await using (var context = CreateContext())
        {
            taskId = await SeedTaskAsync(context);
            var note = Note.Create("Moved the deadline; field team travelling.", Guid.NewGuid(), taskId: taskId);
            context.Notes.Add(note);
            await context.SaveChangesAsync();
            noteId = note.Id;
        }

        await using (var context = CreateContext())
        {
            var note = await context.Notes.SingleAsync(n => n.Id == noteId);

            Assert.Equal(taskId, note.TaskId);
            Assert.Null(note.PartnerId);
            Assert.Null(note.CampaignId);
            Assert.Null(note.ProjectId);
            Assert.Null(note.ContactId);
        }
    }

    /// <summary>
    /// The only place the new foreign key is actually exercised. Nothing deletes a task today — the task
    /// endpoints offer no delete — so this is the constraint proving itself against a direct removal rather
    /// than against a code path that exists.
    /// </summary>
    [Fact]
    public async Task A_task_cannot_be_deleted_out_from_under_a_note()
    {
        Guid taskId;

        await using (var context = CreateContext())
        {
            taskId = await SeedTaskAsync(context);
            context.Notes.Add(Note.Create("Attached.", Guid.NewGuid(), taskId: taskId));
            await context.SaveChangesAsync();
        }

        await using (var deleting = CreateContext())
        {
            var task = await deleting.Tasks.SingleAsync(t => t.Id == taskId);
            deleting.Tasks.Remove(task);

            await Assert.ThrowsAnyAsync<DbUpdateException>(() => deleting.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task Note_round_trips_with_its_owner()
    {
        var author = Guid.NewGuid();
        Guid noteId;
        Guid partnerId;

        await using (var context = CreateContext())
        {
            partnerId = await SeedPartnerAsync(context);
            var note = Note.Create("The partner asked for an extension.", author, partnerId: partnerId);
            context.Notes.Add(note);
            await context.SaveChangesAsync();
            noteId = note.Id;
        }

        await using (var context = CreateContext())
        {
            var loaded = await new NoteRepository(context).GetVisibleByIdAsync(noteId, CancellationToken.None);

            Assert.NotNull(loaded);
            Assert.Equal("The partner asked for an extension.", loaded.Body);
            Assert.Equal(author, loaded.AuthorUserId);
            Assert.Equal(partnerId, loaded.PartnerId);
            Assert.Null(loaded.CampaignId);
            Assert.Null(loaded.ProjectId);
            Assert.Null(loaded.ContactId);
            Assert.False(loaded.IsDeleted);
            // Stamped by the interceptor this suite attaches, which is also what the ordering below rests on.
            Assert.Equal(Now, loaded.CreatedOnUtc);
        }
    }

    /// <summary>The two flags are plain non-null booleans with a false default, but the default is the part
    /// worth proving: it is what lets the migration add them to a populated table with no backfill.</summary>
    [Fact]
    public async Task The_incident_and_follow_up_flags_round_trip()
    {
        Guid flagged;
        Guid plain;

        await using (var context = CreateContext())
        {
            var partnerId = await SeedPartnerAsync(context);
            var incident = Note.Create(
                "Delivery van turned away at the border.", Guid.NewGuid(), partnerId: partnerId,
                isIncident: true, followUpRequired: true);
            var routine = Note.Create("Routine check-in.", Guid.NewGuid(), partnerId: partnerId);
            context.Notes.AddRange(incident, routine);
            await context.SaveChangesAsync();
            flagged = incident.Id;
            plain = routine.Id;
        }

        await using (var context = CreateContext())
        {
            var incident = await context.Notes.SingleAsync(n => n.Id == flagged);
            var routine = await context.Notes.SingleAsync(n => n.Id == plain);

            Assert.True(incident.IsIncident);
            Assert.True(incident.FollowUpRequired);
            Assert.False(routine.IsIncident);
            Assert.False(routine.FollowUpRequired);
        }
    }

    /// <summary>The provenance link, from the other side: a task created by a note write keeps naming that
    /// note across contexts.</summary>
    [Fact]
    public async Task A_task_round_trips_with_its_source_note()
    {
        Guid noteId;
        Guid taskId;

        await using (var context = CreateContext())
        {
            (noteId, taskId) = await SeedNoteWithFollowUpAsync(context);
        }

        await using (var context = CreateContext())
        {
            var task = await context.Tasks.SingleAsync(t => t.Id == taskId);
            var note = await context.Notes.SingleAsync(n => n.Id == noteId);

            Assert.Equal(noteId, task.SourceNoteId);
            Assert.True(note.FollowUpRequired);
        }
    }

    /// <summary>
    /// The lookup a page of notes resolves its follow-ups with. Two notes and two tasks, only one of the tasks
    /// created by a note, so the query has something to leave out in both directions.
    /// </summary>
    [Fact]
    public async Task ListBySourceNoteIds_returns_only_the_tasks_those_notes_caused()
    {
        Guid noteId;
        Guid followUpId;
        Guid unrelatedTaskId;

        await using (var context = CreateContext())
        {
            (noteId, followUpId) = await SeedNoteWithFollowUpAsync(context);
            unrelatedTaskId = await SeedTaskAsync(context);
        }

        await using (var context = CreateContext())
        {
            var repository = new TaskRepository(context);

            var found = await repository.ListBySourceNoteIdsAsync([noteId], CancellationToken.None);
            Assert.Equal([followUpId], found.Select(t => t.Id));
            Assert.DoesNotContain(unrelatedTaskId, found.Select(t => t.Id));

            // A note nothing points at, and the empty input the resolver hands over when a page has no
            // follow-ups at all — both answer with nothing rather than with everything.
            Assert.Empty(await repository.ListBySourceNoteIdsAsync([Guid.NewGuid()], CancellationToken.None));
            Assert.Empty(await repository.ListBySourceNoteIdsAsync([], CancellationToken.None));
        }
    }

    // ── Foreign keys ──────────────────────────────────────────────────────────

    /// <summary>
    /// Why the restrict-on-delete behind <c>SourceNoteId</c> can never fire, proved rather than asserted: a
    /// note is soft-deleted, so retracting one leaves the row the task points at exactly where it was. The
    /// task survives with its link intact, and the note is simply gone from every read.
    /// <para>
    /// This is the whole safety argument for holding the link on the task. If retraction issued a real delete
    /// the constraint would refuse it, and retracting a note that caused a follow-up would fail.
    /// </para>
    /// </summary>
    [Fact]
    public async Task Retracting_a_note_leaves_the_task_it_caused_intact()
    {
        Guid noteId;
        Guid taskId;

        await using (var context = CreateContext())
        {
            (noteId, taskId) = await SeedNoteWithFollowUpAsync(context);
        }

        await using (var context = CreateContext())
        {
            context.Notes.Remove(await context.Notes.SingleAsync(n => n.Id == noteId));

            // No DbUpdateException: the interceptor turned the delete into an update, so the referenced row
            // never went anywhere.
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var task = await context.Tasks.SingleAsync(t => t.Id == taskId);
            Assert.Equal(noteId, task.SourceNoteId);

            // Gone from every read, its row still present underneath — which is what kept the FK satisfied.
            Assert.False(await context.Notes.AnyAsync(n => n.Id == noteId));
            Assert.True(await context.Notes.IgnoreQueryFilters().AnyAsync(n => n.Id == noteId));
        }
    }

    [Fact]
    public async Task An_unknown_source_note_is_refused_by_the_database()
    {
        await using var context = CreateContext();
        var partnerId = await SeedPartnerAsync(context);
        var type = TaskType.Create($"Follow-up-{Guid.NewGuid():N}");
        context.TaskTypes.Add(type);
        await context.SaveChangesAsync();

        context.Tasks.Add(TaskItem.Create(
            "Chase nothing", Now.AddDays(3), Now, type.Id, Guid.NewGuid(), TaskItemPriority.Medium,
            partnerId: partnerId, sourceNoteId: Guid.NewGuid()));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task An_unknown_owner_is_refused_by_the_database()
    {
        await using var context = CreateContext();
        context.Notes.Add(Note.Create("Nowhere", Guid.NewGuid(), partnerId: Guid.NewGuid()));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    /// <summary>A partner a note references cannot be deleted — the FK restricts it. Deleted from a fresh
    /// context on purpose: with the note tracked, EF severs the association in memory and throws
    /// <c>InvalidOperationException</c> before any SQL is sent, which would prove the change tracker's
    /// behaviour rather than the database's.</summary>
    [Fact]
    public async Task A_partner_with_notes_cannot_be_deleted()
    {
        Guid partnerId;

        await using (var context = CreateContext())
        {
            partnerId = await SeedPartnerAsync(context);
            context.Notes.Add(Note.Create("Something worth keeping.", Guid.NewGuid(), partnerId: partnerId));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            context.Partners.Remove((await context.Partners.FindAsync(partnerId))!);

            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }
    }

    /// <summary>The author carries no foreign key — it names a user in another module, so the database has
    /// nothing to check it against. Existence is the write handler's job, through IUserDirectory.</summary>
    [Fact]
    public async Task The_author_carries_no_foreign_key()
    {
        await using var context = CreateContext();
        // The owner is a seeded partner because its FK is real; the author is an id naming nobody, which is
        // exactly the contrast under test — one reference the database checks, one it does not.
        var partnerId = await SeedPartnerAsync(context);
        context.Notes.Add(Note.Create("Written by an id the database never checks.", Guid.NewGuid(),
            partnerId: partnerId));

        await context.SaveChangesAsync();
        Assert.Equal(1, await context.Notes.CountAsync());
    }

    // ── The list specification, translated ────────────────────────────────────

    [Fact]
    public async Task The_search_translates_and_is_case_insensitive()
    {
        await using (var context = CreateContext())
        {
            // One seeded partner owns both — the search is what is under test, not the owner.
            var partnerId = await SeedPartnerAsync(context);
            context.Notes.AddRange(
                Note.Create("The PARTNER asked for an extension", Guid.NewGuid(), partnerId: partnerId),
                Note.Create("Called the contact", Guid.NewGuid(), partnerId: partnerId));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var matching = await new NoteRepository(context).ListAsync(Spec(search: "partner"), CancellationToken.None);

            Assert.Equal("The PARTNER asked for an extension", Assert.Single(matching).Body);
        }
    }

    /// <summary>Newest first. Each note is written through a context whose clock is set deliberately, so the
    /// order under test is the stamped one rather than whatever order the inserts happened to take.</summary>
    [Fact]
    public async Task The_list_returns_the_newest_note_first()
    {
        await WriteAtAsync(Now.AddDays(-2), "Oldest");
        await WriteAtAsync(Now, "Newest");
        await WriteAtAsync(Now.AddDays(-1), "Middle");

        await using var context = CreateContext();
        var notes = await new NoteRepository(context).ListAsync(Spec(), CancellationToken.None);

        Assert.Equal(["Newest", "Middle", "Oldest"], notes.Select(n => n.Body));
    }

    [Fact]
    public async Task The_written_date_window_bounds_both_ends()
    {
        await WriteAtAsync(Now.AddDays(-10), "Before");
        await WriteAtAsync(Now.AddDays(-3), "Inside");
        await WriteAtAsync(Now, "After");

        await using var context = CreateContext();
        var notes = await new NoteRepository(context)
            .ListAsync(Spec(createdFrom: Day(-5), createdTo: Day(-1)), CancellationToken.None);

        Assert.Equal("Inside", Assert.Single(notes).Body);
    }

    /// <summary>
    /// The window is named in days and the column stores an instant, so the upper bound must cover its own day
    /// to the end. Against the old `CreatedOnUtc &lt;= createdTo` a note written at midday on the bound's own
    /// day was excluded, which is what made a one-day window come back empty. This runs against a real database
    /// because it is the SQL translation of the expanded bound that has to be right, not just its meaning.
    /// </summary>
    [Fact]
    public async Task The_upper_bound_includes_notes_written_later_on_its_own_day()
    {
        await WriteAtAsync(Now, "Midday");
        await WriteAtAsync(Now.AddDays(1), "NextDay");

        await using var context = CreateContext();
        var notes = await new NoteRepository(context)
            .ListAsync(Spec(createdTo: Day(0)), CancellationToken.None);

        Assert.Equal("Midday", Assert.Single(notes).Body);
    }

    /// <summary>A one-day window — the same date on both bounds — returns that day rather than nothing.</summary>
    [Fact]
    public async Task A_single_day_window_returns_that_day()
    {
        await WriteAtAsync(Now.AddDays(-1), "DayBefore");
        await WriteAtAsync(Now, "Midday");
        await WriteAtAsync(Now.AddDays(1), "DayAfter");

        await using var context = CreateContext();
        var notes = await new NoteRepository(context)
            .ListAsync(Spec(createdFrom: Day(0), createdTo: Day(0)), CancellationToken.None);

        Assert.Equal("Midday", Assert.Single(notes).Body);
    }

    /// <summary>The paged total counts the matches, not the page — the property that makes one specification
    /// serving both queries safe.</summary>
    [Fact]
    public async Task The_total_counts_matches_rather_than_the_page()
    {
        await using (var context = CreateContext())
        {
            // One partner for the whole page — paging is what is under test, and five owners would only make
            // the fixture slower without changing what it proves.
            var partnerId = await SeedPartnerAsync(context);
            for (var i = 1; i <= 5; i++)
            {
                context.Notes.Add(Note.Create($"Note {i}", Guid.NewGuid(), partnerId: partnerId));
            }

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new NoteRepository(context);
            var spec = Spec(pageSize: 2);

            Assert.Equal(2, (await repository.ListAsync(spec, CancellationToken.None)).Count);
            Assert.Equal(5, await repository.CountAsync(spec, CancellationToken.None));
        }
    }

    private async Task WriteAtAsync(DateTimeOffset writtenOnUtc, string body)
    {
        await using var context = CreateContext(writtenOnUtc);
        var partnerId = await SeedPartnerAsync(context);
        context.Notes.Add(Note.Create(body, Guid.NewGuid(), partnerId: partnerId));
        await context.SaveChangesAsync();
    }

    /// <summary>
    /// The owner filters fold into one OR predicate through <c>OwnerFilter</c>, which composes expression trees.
    /// <c>NotesListSpecificationTests</c> evaluates LINQ-to-objects and says so in its header, so a fold that
    /// could not be translated would pass every assertion there and throw here. This is where that is settled.
    /// </summary>
    [Fact]
    public async Task Filtering_by_two_owner_kinds_returns_the_union_from_the_database()
    {
        Guid partnerId;
        Guid taskId;

        await using (var context = CreateContext())
        {
            partnerId = await SeedPartnerAsync(context);
            taskId = await SeedTaskAsync(context);

            context.Notes.Add(Note.Create("On the partner", Guid.NewGuid(), partnerId: partnerId));
            context.Notes.Add(Note.Create("On the task", Guid.NewGuid(), taskId: taskId));
            context.Notes.Add(Note.Create("Elsewhere", Guid.NewGuid(), partnerId: await SeedPartnerAsync(context)));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new NoteRepository(context);
            var spec = new NotesListSpecification(
                search: null, authorUserIds: null,
                partnerIds: [partnerId], campaignIds: null, projectIds: null, contactIds: null, taskIds: [taskId],
                createdFrom: null, createdTo: null, pageNumber: 1, pageSize: 50);

            var page = await repository.ListAsync(spec, CancellationToken.None);
            var total = await repository.CountAsync(spec, CancellationToken.None);

            // ANDed — what separate Where clauses produce — this is empty for any data, no note having both a
            // partner and a task.
            Assert.Equal(["On the partner", "On the task"], page.Select(n => n.Body).Order());
            Assert.Equal(2, total);
        }
    }

    private sealed class StubCurrentUser : ICurrentUserProvider
    {
        public string? UserId => null;
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
