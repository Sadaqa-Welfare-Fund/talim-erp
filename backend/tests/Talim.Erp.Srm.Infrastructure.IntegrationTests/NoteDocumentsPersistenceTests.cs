using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Interceptors;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Note ↔ document links against real EF and Postgres: they round-trip in the order they were sent, survive
/// retraction exactly as tag links do, and hold the document in place (Restrict) while a note points at it.
/// The by-ids lookup the write path and the reads share respects the soft-delete filter.
/// </summary>
public sealed class NoteDocumentsPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _a;
    private Guid _b;
    private Guid _note;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var country = Country.Create($"Kenya-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var city = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var type = PartnerType.Create($"NGO-{Guid.NewGuid():N}");
        var documentType = DocumentType.Create($"Report-{Guid.NewGuid():N}", "A field report.");
        context.Countries.Add(country);
        context.Cities.Add(city);
        context.PartnerTypes.Add(type);
        context.DocumentTypes.Add(documentType);
        await context.SaveChangesAsync();

        var partner = PartnerTestData.ValidPartner(country.Id, city.Id, type.Id, $"Acme-{Guid.NewGuid():N}");
        context.Partners.Add(partner);
        await context.SaveChangesAsync();

        var a = NewDocument(documentType.Id, partner.Id, "A");
        var b = NewDocument(documentType.Id, partner.Id, "B");
        context.Documents.AddRange(a, b);
        await context.SaveChangesAsync();

        var note = Note.Create("Pump house photo and quote.", Guid.NewGuid(), partnerId: partner.Id, documentIds: [b.Id, a.Id]);
        context.Notes.Add(note);
        await context.SaveChangesAsync();

        (_a, _b, _note) = (a.Id, b.Id, note.Id);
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

    private static Document NewDocument(Guid typeId, Guid partnerId, string title) =>
        Document.Create(
            title, typeId, $"2026/12/{Guid.NewGuid():N}", "photo.jpg", "image/jpeg", 2048, Guid.NewGuid(),
            partnerId: partnerId);

    private static Task<int> LinkCount(SrmDbContext context, Guid noteId) =>
        context.Set<NoteDocument>().CountAsync(link => EF.Property<Guid>(link, "NoteId") == noteId);

    [Fact]
    public async Task Documents_round_trip_in_position_order()
    {
        await using var context = CreateContext();

        var note = await context.Notes.Include(n => n.Documents).SingleAsync(n => n.Id == _note);

        Assert.Equal([_b, _a], note.DocumentIds);
    }

    /// <summary>The retract path as it runs: the by-id read (no include), then the repository's delete.</summary>
    [Fact]
    public async Task Retracting_keeps_the_links()
    {
        await using (var context = CreateContext())
        {
            var repository = new NoteRepository(context);
            var note = await repository.GetVisibleByIdAsync(_note, CancellationToken.None);
            await repository.DeleteAsync(note!, CancellationToken.None);
            await context.SaveChangesAsync();
        }

        await using var reread = CreateContext();
        Assert.Equal(2, await LinkCount(reread, _note));
    }

    /// <summary>Same trap as tags: with the links tracked, a cascade would mark them deleted.</summary>
    [Fact]
    public async Task Retracting_keeps_the_links_even_when_they_were_loaded()
    {
        await using (var context = CreateContext())
        {
            var note = await context.Notes.Include(n => n.Documents).SingleAsync(n => n.Id == _note);
            await new NoteRepository(context).DeleteAsync(note, CancellationToken.None);
            await context.SaveChangesAsync();
        }

        await using var reread = CreateContext();
        Assert.Equal(2, await LinkCount(reread, _note));
    }

    [Fact]
    public async Task A_document_on_a_note_cannot_be_hard_deleted()
    {
        await using var context = CreateContext();

        await Assert.ThrowsAnyAsync<Exception>(() =>
            context.Documents.IgnoreQueryFilters().Where(d => d.Id == _a).ExecuteDeleteAsync());
    }

    [Fact]
    public async Task ListByIdsAsync_skips_removed_documents()
    {
        await using (var context = CreateContext())
        {
            var repository = new DocumentRepository(context);
            var b = await repository.GetVisibleByIdAsync(_b, CancellationToken.None);
            await repository.DeleteAsync(b!, CancellationToken.None);
            await context.SaveChangesAsync();
        }

        await using var reread = CreateContext();
        var found = await new DocumentRepository(reread).ListByIdsAsync([_a, _b], CancellationToken.None);

        Assert.Equal([_a], found.Select(d => d.Id));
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
