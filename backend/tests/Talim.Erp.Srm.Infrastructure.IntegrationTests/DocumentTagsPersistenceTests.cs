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
using Talim.Erp.Srm.Domain.Documents.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Document tags against real EF and Postgres: the list carries them, the list filter ANDs one EXISTS per tag in
/// page and count alike, the by-id read loads them so an edit diffs rather than re-inserts, and removal leaves
/// the links where they are.
/// <para>
/// <strong>The soft-delete policy</strong> is Note's: a removed document is a record that survives, invisible,
/// and its tags survive with it — whether or not the links were loaded. The by-id read <em>does</em> load them
/// now, so the removal path is exactly the trap AGENTS.md names; the mapping's <c>ClientNoAction</c> is what keeps
/// EF from cascading the soft delete into a hard one. The contexts attach the SharedKernel interceptors, without
/// which <c>Remove()</c> is a real DELETE and the removal cases prove nothing.
/// </para>
/// </summary>
public sealed class DocumentTagsPersistenceTests : IAsyncLifetime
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
        var documentType = DocumentType.Create($"MoU-{Guid.NewGuid():N}", "The signed agreement.");
        var red = Tag.Create($"Red-{Guid.NewGuid():N}");
        var blue = Tag.Create($"Blue-{Guid.NewGuid():N}");
        context.Countries.Add(country);
        context.Cities.Add(city);
        context.PartnerTypes.Add(type);
        context.DocumentTypes.Add(documentType);
        context.Tags.AddRange(red, blue);
        await context.SaveChangesAsync();

        var partner = PartnerTestData.ValidPartner(country.Id, city.Id, type.Id, $"Acme-{Guid.NewGuid():N}");
        context.Partners.Add(partner);
        await context.SaveChangesAsync();

        var both = NewDocument(documentType.Id, partner.Id, "Both", red.Id, blue.Id);
        var onlyRed = NewDocument(documentType.Id, partner.Id, "OnlyRed", red.Id);
        var none = NewDocument(documentType.Id, partner.Id, "None");
        context.Documents.AddRange(both, onlyRed, none);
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

    private static Document NewDocument(Guid typeId, Guid partnerId, string title, params Guid[] tagIds) =>
        Document.Create(
            title, typeId, $"2026/07/{Guid.NewGuid():N}", "mou.pdf", "application/pdf", 2048, Guid.NewGuid(),
            partnerId: partnerId, tagIds: tagIds);

    private static DocumentsListSpecification Spec(IEnumerable<Guid>? tagIds) =>
        new(null, null, null, null, null, null, null, null, null, null, 1, 50, tagIds: tagIds);

    private static Task<int> LinkCount(SrmDbContext context, Guid documentId) =>
        context.Set<DocumentTag>().CountAsync(link => EF.Property<Guid>(link, "DocumentId") == documentId);

    [Fact]
    public async Task The_list_carries_each_documents_tags()
    {
        await using var context = CreateContext();

        var documents = await new DocumentRepository(context).ListAsync(Spec(null), CancellationToken.None);

        Assert.Equal(new[] { _red, _blue }.Order(), documents.Single(d => d.Id == _both).TagIds.Order());
        Assert.Empty(documents.Single(d => d.Title == "None").TagIds);
    }

    [Fact]
    public async Task The_list_filter_ANDs_the_tags_in_page_and_count()
    {
        await using var context = CreateContext();
        var repository = new DocumentRepository(context);

        var red = await repository.ListAsync(Spec([_red]), CancellationToken.None);
        var redAndBlue = await repository.ListAsync(Spec([_red, _blue, _red]), CancellationToken.None);

        Assert.Equal(["Both", "OnlyRed"], red.Select(d => d.Title).Order());
        Assert.Equal(["Both"], redAndBlue.Select(d => d.Title));
        Assert.Equal(1, await repository.CountAsync(Spec([_red, _blue]), CancellationToken.None));
        Assert.Equal(3, await repository.CountAsync(Spec(null), CancellationToken.None));
    }

    /// <summary>The edit path as it runs: the by-id read, a replace that keeps one tag and drops another. Without
    /// the by-id Include the kept tag would look new and its re-insert would break the composite key.</summary>
    [Fact]
    public async Task An_edit_through_the_by_id_read_diffs_the_links()
    {
        await using (var context = CreateContext())
        {
            var repository = new DocumentRepository(context);
            var document = await repository.GetVisibleByIdAsync(_both, CancellationToken.None);
            Assert.Equal(2, document!.Tags.Count);

            document.SetTags([_red]);
            await repository.UpdateAsync(document, CancellationToken.None);
            await context.SaveChangesAsync();
        }

        await using var reread = CreateContext();
        var stored = await reread.Set<DocumentTag>()
            .Where(link => EF.Property<Guid>(link, "DocumentId") == _both)
            .Select(link => link.TagId)
            .ToListAsync();
        Assert.Equal([_red], stored);
    }

    /// <summary>The removal path as it runs: the by-id read (which loads the links), then the repository's
    /// delete.</summary>
    [Fact]
    public async Task Removing_a_document_keeps_its_tag_links_and_hides_it_from_the_filter()
    {
        await using (var context = CreateContext())
        {
            var repository = new DocumentRepository(context);
            var document = await repository.GetVisibleByIdAsync(_onlyRed, CancellationToken.None);
            Assert.Single(document!.Tags);

            await repository.DeleteAsync(document, CancellationToken.None);
            await context.SaveChangesAsync();
        }

        await using var reread = CreateContext();
        Assert.Equal(1, await LinkCount(reread, _onlyRed));
        Assert.True(await reread.Documents.IgnoreQueryFilters().AnyAsync(d => d.Id == _onlyRed && d.IsDeleted));
        var red = await new DocumentRepository(reread).ListAsync(Spec([_red]), CancellationToken.None);
        Assert.Equal(["Both"], red.Select(d => d.Title));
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
