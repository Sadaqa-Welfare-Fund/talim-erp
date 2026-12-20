using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Interceptors;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Note tags against real EF and Postgres: the list — a note's only read — carries them, the list filter ANDs one
/// EXISTS per tag in page and count alike, and retraction leaves the links where they are.
/// <para>
/// <strong>The soft-delete policy.</strong> A retracted note is a record that survives, invisible; its tags are
/// part of that record and survive with it. That holds whether or not the links were loaded when the note was
/// removed — a soft-deleted parent must never hard-delete its children (AGENTS.md). The contexts attach the
/// SharedKernel interceptors for that reason: without them <c>Remove()</c> is a real DELETE and the retraction
/// cases prove nothing.
/// </para>
/// </summary>
public sealed class NoteTagsPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 7, 29, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _both;
    private Guid _onlyRed;
    private Guid _red;
    private Guid _blue;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var country = Country.Create($"Kenya-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var city = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var type = PartnerType.Create($"NGO-{Guid.NewGuid():N}");
        var red = Tag.Create($"Red-{Guid.NewGuid():N}");
        var blue = Tag.Create($"Blue-{Guid.NewGuid():N}");
        context.Countries.Add(country);
        context.Cities.Add(city);
        context.PartnerTypes.Add(type);
        context.Tags.AddRange(red, blue);
        await context.SaveChangesAsync();

        var partner = PartnerTestData.ValidPartner(country.Id, city.Id, type.Id, $"Acme-{Guid.NewGuid():N}");
        context.Partners.Add(partner);
        await context.SaveChangesAsync();

        var both = NewNote(partner.Id, "Both", red.Id, blue.Id);
        var onlyRed = NewNote(partner.Id, "OnlyRed", red.Id);
        var none = NewNote(partner.Id, "None");
        context.Notes.AddRange(both, onlyRed, none);
        await context.SaveChangesAsync();

        (_both, _onlyRed, _red, _blue) = (both.Id, onlyRed.Id, red.Id, blue.Id);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext()
    {
        var user = new StubCurrentUser();
        var clock = new FixedClock(Now);

        return new SrmDbContext(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql(_db.GetConnectionString())
            .AddInterceptors(new SoftDeleteInterceptor(user, clock), new AuditableEntityInterceptor(user, clock))
            .Options);
    }

    private static Note NewNote(Guid partnerId, string body, params Guid[] tagIds) =>
        Note.Create(body, Guid.NewGuid(), partnerId: partnerId, tagIds: tagIds);

    private static NotesListSpecification Spec(IEnumerable<Guid>? tagIds) =>
        new(null, null, null, null, null, null, null, null, null, 1, 50, tagIds: tagIds);

    private static Task<int> LinkCount(SrmDbContext context, Guid noteId) =>
        context.Set<NoteTag>().CountAsync(link => EF.Property<Guid>(link, "NoteId") == noteId);

    [Fact]
    public async Task The_list_carries_each_notes_tags()
    {
        await using var context = CreateContext();

        var notes = await new NoteRepository(context).ListAsync(Spec(null), CancellationToken.None);

        Assert.Equal(new[] { _red, _blue }.Order(), notes.Single(n => n.Id == _both).TagIds.Order());
        Assert.Empty(notes.Single(n => n.Body == "None").TagIds);
    }

    [Fact]
    public async Task The_list_filter_ANDs_the_tags_in_page_and_count()
    {
        await using var context = CreateContext();
        var repository = new NoteRepository(context);

        var red = await repository.ListAsync(Spec([_red]), CancellationToken.None);
        var redAndBlue = await repository.ListAsync(Spec([_red, _blue, _red]), CancellationToken.None);

        Assert.Equal(["Both", "OnlyRed"], red.Select(n => n.Body).Order());
        Assert.Equal(["Both"], redAndBlue.Select(n => n.Body));
        Assert.Equal(1, await repository.CountAsync(Spec([_red, _blue]), CancellationToken.None));
        Assert.Equal(3, await repository.CountAsync(Spec(null), CancellationToken.None));
    }

    /// <summary>The retract path as it runs: the by-id read, then the repository's delete.</summary>
    [Fact]
    public async Task Retracting_a_note_keeps_its_tag_links_and_hides_it_from_the_filter()
    {
        await using (var context = CreateContext())
        {
            var repository = new NoteRepository(context);
            var note = await repository.GetVisibleByIdAsync(_onlyRed, CancellationToken.None);
            await repository.DeleteAsync(note!, CancellationToken.None);
            await context.SaveChangesAsync();
        }

        await using var reread = CreateContext();
        Assert.Equal(1, await LinkCount(reread, _onlyRed));
        var red = await new NoteRepository(reread).ListAsync(Spec([_red]), CancellationToken.None);
        Assert.Equal(["Both"], red.Select(n => n.Body));
    }

    /// <summary>The trap AGENTS.md names: with the links tracked, EF's cascade would mark them deleted the moment
    /// the note is removed, and the interceptor only rescues the note itself.</summary>
    [Fact]
    public async Task Retracting_a_note_keeps_its_tag_links_even_when_they_were_loaded()
    {
        await using (var context = CreateContext())
        {
            var note = await context.Notes.Include(n => n.Tags).SingleAsync(n => n.Id == _both);
            Assert.Equal(2, note.Tags.Count);

            await new NoteRepository(context).DeleteAsync(note, CancellationToken.None);
            await context.SaveChangesAsync();
        }

        await using var reread = CreateContext();
        Assert.Equal(2, await LinkCount(reread, _both));
        Assert.True(await reread.Notes.IgnoreQueryFilters().AnyAsync(n => n.Id == _both && n.IsDeleted));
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
