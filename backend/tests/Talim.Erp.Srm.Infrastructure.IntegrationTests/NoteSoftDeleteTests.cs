using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Interceptors;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The load-bearing suite for this aggregate: retraction is a soft delete, and everything about it is a
/// property of machinery rather than of code written here. The interceptor turns a delete into an update, the
/// global query filter hides the row, and the repository's by-id read has to agree with both.
/// <para>
/// Unlike the other suites in this project, these contexts attach the SharedKernel interceptors explicitly.
/// They are wired at the composition root in production, and a context built straight from
/// <c>DbContextOptionsBuilder</c> has neither — which for every other aggregate only means the audit columns go
/// unstamped, but here would mean <c>Remove()</c> issuing a real SQL DELETE and the suite proving nothing.
/// </para>
/// </summary>
public sealed class NoteSoftDeleteTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 7, 29, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    /// <summary>Soft delete first, then audit: the interceptor flips the entry from Deleted to Modified, and
    /// the audit stamp has to see a Modified row. That is the order the composition root registers them in.</summary>
    private SrmDbContext CreateContext(string? actingUserId = null)
    {
        var user = new StubCurrentUser(actingUserId);
        var clock = new FixedClock(Now);

        return new SrmDbContext(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql(_db.GetConnectionString())
            .AddInterceptors(new SoftDeleteInterceptor(user, clock), new AuditableEntityInterceptor(user, clock))
            .Options);
    }

    /// <summary>
    /// A note needs an owner, and the owner FK is <c>Restrict</c>, so the row has to exist first. Nothing in
    /// this suite is about the owner — it is about what retraction does — so every note here hangs off one
    /// seeded partner.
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

    private static Note NewNote(Guid partnerId, string body = "The kickoff went well.", Guid? authorUserId = null) =>
        Note.Create(body, authorUserId ?? Guid.NewGuid(), partnerId: partnerId);

    private static NotesListSpecification Spec(string? search = null, Guid[]? authorUserIds = null) =>
        new(search, authorUserIds, null, null, null, null, null, null, null, 1, 50);

    // ── Retraction hides without destroying ───────────────────────────────────

    /// <summary>
    /// The whole mechanism in one test: the row survives the retraction, marked and stamped, while leaving
    /// every read. Part (c) is the one that pins <c>NoteByIdSpecification</c> — a regression to the inherited
    /// key lookup breaks it and nothing else would.
    /// </summary>
    [Fact]
    public async Task Retracting_a_note_hides_it_everywhere_but_keeps_the_row()
    {
        var actor = Guid.NewGuid();
        Guid noteId;

        await using (var context = CreateContext(actor.ToString()))
        {
            var note = NewNote(await SeedPartnerAsync(context), authorUserId: actor);
            context.Notes.Add(note);
            await context.SaveChangesAsync();
            noteId = note.Id;
        }

        await using (var context = CreateContext(actor.ToString()))
        {
            var repository = new NoteRepository(context);
            var note = await repository.GetVisibleByIdAsync(noteId, CancellationToken.None);
            await repository.DeleteAsync(note!, CancellationToken.None);
            // The repository's SaveChangesAsync is a no-op — TransactionBehavior owns the real save in
            // production, so a test driving the repository directly commits through the context itself.
            await context.SaveChangesAsync();
        }

        await using (var freshContext = CreateContext())
        {
            // (a) Gone from the list.
            Assert.Empty(await new NoteRepository(freshContext).ListAsync(Spec(), CancellationToken.None));

            // (b) The row is still there, marked and stamped with who and when.
            var row = await freshContext.Notes.IgnoreQueryFilters().SingleAsync(n => n.Id == noteId);
            Assert.True(row.IsDeleted);
            Assert.Equal(Now, row.DeletedOnUtc);
            Assert.Equal(actor.ToString(), row.DeletedBy);
            Assert.Equal("The kickoff went well.", row.Body);

            // (c) And unreachable by id — the property NoteByIdSpecification exists to guarantee.
            Assert.Null(await new NoteRepository(freshContext).GetVisibleByIdAsync(noteId, CancellationToken.None));
        }
    }

    /// <summary>No filter reveals a retracted note: the exclusion is the global filter, so it applies before
    /// anything the caller asked for.</summary>
    [Fact]
    public async Task No_filter_brings_a_retracted_note_back()
    {
        var author = Guid.NewGuid();
        Guid noteId;

        await using (var context = CreateContext())
        {
            var note = NewNote(await SeedPartnerAsync(context), "Three unanswered emails", author);
            context.Notes.Add(note);
            await context.SaveChangesAsync();
            noteId = note.Id;
        }

        await using (var context = CreateContext())
        {
            var repository = new NoteRepository(context);
            await repository.DeleteAsync(
                (await repository.GetVisibleByIdAsync(noteId, CancellationToken.None))!, CancellationToken.None);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new NoteRepository(context);

            Assert.Empty(await repository.ListAsync(Spec(authorUserIds: [author]), CancellationToken.None));
            Assert.Empty(await repository.ListAsync(Spec(search: "unanswered"), CancellationToken.None));
            // The total drops with the note, because the count runs through the same filter.
            Assert.Equal(0, await repository.CountAsync(Spec(), CancellationToken.None));
        }
    }

    /// <summary>Retracting twice is a 404 the second time, not a second retraction: the read that precedes the
    /// authorship check cannot see the note, so the handler never reaches the delete. The original stamp is
    /// therefore untouched.</summary>
    [Fact]
    public async Task Retracting_an_already_retracted_note_finds_nothing_and_changes_nothing()
    {
        Guid noteId;

        await using (var context = CreateContext("first-actor"))
        {
            var note = NewNote(await SeedPartnerAsync(context));
            context.Notes.Add(note);
            await context.SaveChangesAsync();
            noteId = note.Id;
        }

        await using (var context = CreateContext("first-actor"))
        {
            var repository = new NoteRepository(context);
            await repository.DeleteAsync(
                (await repository.GetVisibleByIdAsync(noteId, CancellationToken.None))!, CancellationToken.None);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext("second-actor"))
        {
            // The second attempt cannot even load it — which is the 404 the endpoint answers.
            Assert.Null(await new NoteRepository(context).GetVisibleByIdAsync(noteId, CancellationToken.None));
        }

        await using (var context = CreateContext())
        {
            var row = await context.Notes.IgnoreQueryFilters().SingleAsync(n => n.Id == noteId);

            Assert.Equal("first-actor", row.DeletedBy);
            Assert.Equal(Now, row.DeletedOnUtc);
        }
    }

    /// <summary>A live note is unaffected by another note's retraction — the filter is per-row, not per-table.</summary>
    [Fact]
    public async Task Retracting_one_note_leaves_the_others()
    {
        Guid retractedId;

        await using (var context = CreateContext())
        {
            var partnerId = await SeedPartnerAsync(context);
            var retracted = NewNote(partnerId, "Gone");
            var kept = NewNote(partnerId, "Kept");
            context.Notes.AddRange(retracted, kept);
            await context.SaveChangesAsync();
            retractedId = retracted.Id;
        }

        await using (var context = CreateContext())
        {
            var repository = new NoteRepository(context);
            await repository.DeleteAsync(
                (await repository.GetVisibleByIdAsync(retractedId, CancellationToken.None))!, CancellationToken.None);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var remaining = await new NoteRepository(context).ListAsync(Spec(), CancellationToken.None);

            Assert.Equal("Kept", Assert.Single(remaining).Body);
            Assert.Equal(2, await context.Notes.IgnoreQueryFilters().CountAsync());
        }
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
