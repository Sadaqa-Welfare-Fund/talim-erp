using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Interceptors;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The "notes this file is on" lookup against real EF and Postgres: it finds notes through the link table,
/// leaves retracted ones out, orders newest first and loads tags and links.
/// </summary>
public sealed class NotesByDocumentIdsPersistenceTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private DateTimeOffset _now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private Guid _a;
    private Guid _b;
    private Guid _tag;
    private Guid _older;
    private Guid _newer;
    private Guid _retracted;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using (var setup = CreateContext())
        {
            await setup.Database.MigrateAsync();
        }

        await using var context = CreateContext();
        var country = Country.Create($"Kenya-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var city = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var type = PartnerType.Create($"NGO-{Guid.NewGuid():N}");
        var documentType = DocumentType.Create($"Report-{Guid.NewGuid():N}", "A field report.");
        var tag = Tag.Create($"Water-{Guid.NewGuid():N}");
        context.AddRange(country, city, type, documentType, tag);
        await context.SaveChangesAsync();

        var partner = PartnerTestData.ValidPartner(country.Id, city.Id, type.Id, $"Acme-{Guid.NewGuid():N}");
        context.Partners.Add(partner);
        await context.SaveChangesAsync();

        var a = NewDocument(documentType.Id, partner.Id);
        var b = NewDocument(documentType.Id, partner.Id);
        context.Documents.AddRange(a, b);
        await context.SaveChangesAsync();
        (_a, _b, _tag) = (a.Id, b.Id, tag.Id);

        _older = await AddNote(partner.Id, "Older", [a.Id], [tag.Id]);
        _newer = await AddNote(partner.Id, "Newer", [a.Id, b.Id], []);
        _retracted = await AddNote(partner.Id, "Retracted", [a.Id], []);

        await using var retract = CreateContext();
        var repository = new NoteRepository(retract);
        await repository.DeleteAsync((await repository.GetVisibleByIdAsync(_retracted, CancellationToken.None))!, CancellationToken.None);
        await retract.SaveChangesAsync();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private async Task<Guid> AddNote(Guid partnerId, string body, Guid[] documentIds, Guid[] tagIds)
    {
        _now = _now.AddMinutes(1);
        await using var context = CreateContext();
        var note = Note.Create(body, Guid.NewGuid(), partnerId: partnerId, tagIds: tagIds, documentIds: documentIds);
        context.Notes.Add(note);
        await context.SaveChangesAsync();
        return note.Id;
    }

    private SrmDbContext CreateContext()
    {
        var user = new StubCurrentUser();
        var clock = new FixedClock(_now);

        return new SrmDbContext(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql(_db.GetConnectionString())
            .AddInterceptors(new SoftDeleteInterceptor(user, clock), new AuditableEntityInterceptor(user, clock))
            .Options);
    }

    private static Document NewDocument(Guid typeId, Guid partnerId) =>
        Document.Create(
            "Report", typeId, $"2026/12/{Guid.NewGuid():N}", "report.pdf", "application/pdf", 2048, Guid.NewGuid(),
            partnerId: partnerId);

    [Fact]
    public async Task ListByDocumentIds_returns_visible_notes_newest_first()
    {
        await using var context = CreateContext();

        var notes = await new NoteRepository(context).ListByDocumentIdsAsync([_a], CancellationToken.None);

        Assert.Equal([_newer, _older], notes.Select(n => n.Id));
    }

    [Fact]
    public async Task ListByDocumentIds_loads_tags_and_links()
    {
        await using var context = CreateContext();

        var notes = await new NoteRepository(context).ListByDocumentIdsAsync([_b], CancellationToken.None);

        var newer = Assert.Single(notes);
        Assert.Equal([_a, _b], newer.DocumentIds);

        var onA = await new NoteRepository(context).ListByDocumentIdsAsync([_a], CancellationToken.None);
        Assert.Equal([_tag], onA.Single(n => n.Id == _older).TagIds);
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
