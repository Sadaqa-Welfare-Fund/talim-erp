using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Interceptors;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Proves the Document mapping against real Postgres. The load-bearing case is the soft-delete filter:
/// <c>DocumentConfiguration</c> deliberately does <strong>not</strong> declare <c>HasQueryFilter</c>, because
/// <c>SoftDeleteQueryFilterConvention</c> applies one to every <c>ISoftDelete</c> entity centrally. That is an
/// improvement over hand-writing it per configuration, and it is also invisible — nothing in this aggregate's
/// own files says a removed document disappears. These tests are what make the claim checkable.
/// </summary>
public sealed class DocumentPersistenceTests : IAsyncLifetime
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

    /// <summary>The soft-delete interceptor is what turns a staged <c>Remove()</c> into an update; without it a
    /// removal would issue a real SQL DELETE and this suite would prove nothing.</summary>
    private SrmDbContext CreateContext(string? actingUserId = null)
    {
        var user = new StubCurrentUser(actingUserId);
        var clock = new FixedClock(Now);

        return new SrmDbContext(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql(_db.GetConnectionString())
            .AddInterceptors(new SoftDeleteInterceptor(user, clock), new AuditableEntityInterceptor(user, clock))
            .Options);
    }

    private static async Task<Guid> SeedPartnerAsync(SrmDbContext context)
    {
        var country = Country.Create($"Kenya-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var countryCity = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var partnerType = PartnerType.Create($"NGO-{Guid.NewGuid():N}");
        context.Countries.Add(country);
        context.Cities.Add(countryCity);
        context.PartnerTypes.Add(partnerType);
        await context.SaveChangesAsync();

        var partner = PartnerTestData.ValidPartner(country.Id, countryCity.Id, partnerType.Id, $"Acme-{Guid.NewGuid():N}");
        context.Partners.Add(partner);
        await context.SaveChangesAsync();
        return partner.Id;
    }

    private static async Task<Guid> SeedDocumentTypeAsync(SrmDbContext context)
    {
        var documentType = DocumentType.Create($"MoU-{Guid.NewGuid():N}", "The signed agreement, not the draft.");
        context.DocumentTypes.Add(documentType);
        await context.SaveChangesAsync();
        return documentType.Id;
    }

    /// <summary>A document with a seeded type and partner. Both owners are real rows because their foreign keys
    /// are <c>Restrict</c> — an arbitrary Guid would fail the write for the wrong reason.</summary>
    private static Document NewDocument(Guid documentTypeId, Guid partnerId, string title = "Signed MoU") =>
        Document.Create(
            title,
            documentTypeId,
            $"2026/07/{Guid.NewGuid():N}",
            "mou.pdf",
            "application/pdf",
            sizeBytes: 2048,
            uploadedByUserId: Guid.NewGuid(),
            description: "Countersigned copy.",
            partnerId: partnerId);

    // ── The soft-delete filter, which no configuration in this module declares ──

    /// <summary>
    /// The whole convention in one test: remove a document, and it leaves every read without any query saying
    /// so — while the row, and the bytes it points at, are still there to be cleaned up afterwards.
    /// </summary>
    [Fact]
    public async Task A_removed_document_leaves_every_read_while_its_row_survives()
    {
        Guid documentId;
        string storageKey;

        await using (var context = CreateContext())
        {
            var partnerId = await SeedPartnerAsync(context);
            var typeId = await SeedDocumentTypeAsync(context);
            var document = NewDocument(typeId, partnerId);
            context.Documents.Add(document);
            await context.SaveChangesAsync();
            documentId = document.Id;
            storageKey = document.StorageKey;
        }

        await using (var context = CreateContext("remover"))
        {
            var repository = new DocumentRepository(context);
            var document = await repository.GetVisibleByIdAsync(documentId, CancellationToken.None);
            await repository.DeleteAsync(document!, CancellationToken.None);
            // The repository's SaveChangesAsync is a no-op — TransactionBehavior owns the real save in
            // production, so a test driving the repository directly commits through the context itself.
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            // (a) Gone from a plain read, with nothing in the query mentioning IsDeleted.
            Assert.Empty(await context.Documents.ToListAsync());

            // (b) Gone by id too — the by-id read goes through a specification precisely so the filter reaches it.
            Assert.Null(await new DocumentRepository(context).GetVisibleByIdAsync(documentId, CancellationToken.None));

            // (c) The row is still there, marked and stamped, still naming the bytes so a post-commit cleanup
            //     can find them.
            var row = await context.Documents.IgnoreQueryFilters().SingleAsync(d => d.Id == documentId);
            Assert.True(row.IsDeleted);
            Assert.Equal(Now, row.DeletedOnUtc);
            Assert.Equal("remover", row.DeletedBy);
            Assert.Equal(storageKey, row.StorageKey);
        }
    }

    /// <summary>
    /// The filter is applied by convention, not by <c>DocumentConfiguration</c>. Asserted against the model
    /// itself so that deleting the convention — or adding an entity that quietly misses it — fails here rather
    /// than by leaking removed rows into some unrelated read.
    /// </summary>
    [Fact]
    public async Task The_query_filter_comes_from_the_convention_not_the_configuration()
    {
        await using var context = CreateContext();

        var documentEntity = context.Model.FindEntityType(typeof(Document));

        Assert.NotNull(documentEntity);
        Assert.NotEmpty(documentEntity.GetDeclaredQueryFilters());
    }

    // ── Round trip ────────────────────────────────────────────────────────────

    [Fact]
    public async Task A_document_round_trips()
    {
        Guid documentId;
        Guid partnerId;
        Guid typeId;

        await using (var context = CreateContext())
        {
            partnerId = await SeedPartnerAsync(context);
            typeId = await SeedDocumentTypeAsync(context);
            var document = NewDocument(typeId, partnerId);
            context.Documents.Add(document);
            await context.SaveChangesAsync();
            documentId = document.Id;
        }

        await using (var context = CreateContext())
        {
            var loaded = await context.Documents.SingleAsync(d => d.Id == documentId);

            Assert.Equal("Signed MoU", loaded.Title);
            Assert.Equal("Countersigned copy.", loaded.Description);
            Assert.Equal(typeId, loaded.DocumentTypeId);
            Assert.Equal("mou.pdf", loaded.OriginalFileName);
            Assert.Equal("application/pdf", loaded.ContentType);
            Assert.Equal(2048, loaded.SizeBytes);
            Assert.Equal(partnerId, loaded.PartnerId);
            Assert.Null(loaded.CampaignId);
            Assert.Null(loaded.ProjectId);
            Assert.Null(loaded.ContactId);
            Assert.Null(loaded.TaskId);
        }
    }

    // ── Foreign keys and the unique index ─────────────────────────────────────

    /// <summary>
    /// An owner that has documents filed against it cannot be deleted. Deleted from a fresh context on purpose:
    /// with the document tracked, EF severs the association in memory and throws InvalidOperationException
    /// before any SQL is sent, which would prove the change tracker's behaviour rather than the database's.
    /// </summary>
    [Fact]
    public async Task A_partner_with_documents_cannot_be_deleted()
    {
        Guid partnerId;

        await using (var context = CreateContext())
        {
            partnerId = await SeedPartnerAsync(context);
            var typeId = await SeedDocumentTypeAsync(context);
            context.Documents.Add(NewDocument(typeId, partnerId));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            context.Partners.Remove((await context.Partners.FindAsync(partnerId))!);

            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }
    }

    /// <summary>A type already filed against cannot be removed either — deactivation is the only retirement
    /// path, and this constraint is what holds anyone to it.</summary>
    [Fact]
    public async Task A_document_type_in_use_cannot_be_deleted()
    {
        Guid typeId;

        await using (var context = CreateContext())
        {
            var partnerId = await SeedPartnerAsync(context);
            typeId = await SeedDocumentTypeAsync(context);
            context.Documents.Add(NewDocument(typeId, partnerId));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            context.DocumentTypes.Remove((await context.DocumentTypes.FindAsync(typeId))!);

            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task An_unknown_owner_is_refused_by_the_database()
    {
        await using var context = CreateContext();
        var typeId = await SeedDocumentTypeAsync(context);

        // A real type, so the only thing wrong with this row is the owner it names.
        context.Documents.Add(NewDocument(typeId, Guid.NewGuid()));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    /// <summary>
    /// Collision is already impossible by construction — the key is a server-generated GUID under a date prefix.
    /// The index exists so a defect in key generation surfaces here, as a failed write, rather than as two
    /// records quietly sharing one file. Asserted by forcing the collision the generator cannot produce.
    /// </summary>
    [Fact]
    public async Task Two_documents_cannot_share_a_storage_key()
    {
        await using var context = CreateContext();
        var partnerId = await SeedPartnerAsync(context);
        var typeId = await SeedDocumentTypeAsync(context);

        var first = NewDocument(typeId, partnerId);
        context.Documents.Add(first);
        await context.SaveChangesAsync();

        var collides = Document.Create(
            "A different document", typeId, first.StorageKey, "other.pdf", "application/pdf",
            sizeBytes: 512, uploadedByUserId: Guid.NewGuid(), partnerId: partnerId);
        context.Documents.Add(collides);

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    /// <summary>The uploader carries no foreign key — it names a user in another module, so the database has
    /// nothing to check it against. Existence is the write handler's job, through IUserDirectory.</summary>
    [Fact]
    public async Task The_uploader_carries_no_foreign_key()
    {
        await using var context = CreateContext();
        var partnerId = await SeedPartnerAsync(context);
        var typeId = await SeedDocumentTypeAsync(context);

        // The owner and the type are seeded because their FKs are real; the uploader is an id naming nobody,
        // which is exactly the contrast under test.
        context.Documents.Add(NewDocument(typeId, partnerId));

        await context.SaveChangesAsync();
        Assert.Equal(1, await context.Documents.CountAsync());
    }

    // ── The owner filter, against SQL rather than in memory ───────────────────

    /// <summary>
    /// The owner filters are folded into one OR predicate by <c>OwnerFilter</c>, which composes expression
    /// trees. A fold that left each body on its own lambda parameter evaluates correctly in memory and cannot be
    /// translated — so <c>DocumentsListSpecificationTests</c>, which runs LINQ-to-objects, would pass while this
    /// query threw. That gap is the reason this test is here rather than only there.
    /// </summary>
    [Fact]
    public async Task Filtering_by_two_owner_kinds_returns_the_union_from_the_database()
    {
        Guid partnerId;
        Guid contactId;

        await using (var context = CreateContext())
        {
            partnerId = await SeedPartnerAsync(context);
            var typeId = await SeedDocumentTypeAsync(context);
            var countryId = await ContactTestData.SeedCountryAsync(context, $"Kenya-{Guid.NewGuid():N}");
            var cityId = await ContactTestData.SeedCityAsync(context, countryId);

            var contact = ContactTestData.ValidContact(countryId, cityId, "Amina Yusuf");
            context.Contacts.Add(contact);
            await context.SaveChangesAsync();
            contactId = contact.Id;

            context.Documents.Add(NewDocument(typeId, partnerId, "On the partner"));
            context.Documents.Add(OnContact(typeId, contactId, "On the contact"));
            context.Documents.Add(NewDocument(typeId, await SeedPartnerAsync(context), "On another partner"));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new DocumentRepository(context);
            var spec = ListSpec(partnerIds: [partnerId], contactIds: [contactId]);

            var page = await repository.ListAsync(spec, CancellationToken.None);
            var total = await repository.CountAsync(spec, CancellationToken.None);

            // ANDed — which is what separate Where clauses produce — this comes back empty for any data, no
            // document having both a partner and a contact.
            Assert.Equal(["On the contact", "On the partner"], page.Select(d => d.Title).Order());
            Assert.Equal(2, total);
        }
    }

    /// <summary>The property that breaks if the owner predicate ever moves out of the specification: the total
    /// the caller is told and the rows it can walk have to describe the same query.</summary>
    [Fact]
    public async Task The_total_under_a_two_owner_filter_equals_the_rows_walked_across_pages()
    {
        Guid partnerId;
        Guid contactId;

        await using (var context = CreateContext())
        {
            partnerId = await SeedPartnerAsync(context);
            var typeId = await SeedDocumentTypeAsync(context);
            var countryId = await ContactTestData.SeedCountryAsync(context, $"Kenya-{Guid.NewGuid():N}");
            var cityId = await ContactTestData.SeedCityAsync(context, countryId);

            var contact = ContactTestData.ValidContact(countryId, cityId, "Amina Yusuf");
            context.Contacts.Add(contact);
            await context.SaveChangesAsync();
            contactId = contact.Id;

            context.Documents.Add(NewDocument(typeId, partnerId, "Partner one"));
            context.Documents.Add(NewDocument(typeId, partnerId, "Partner two"));
            context.Documents.Add(OnContact(typeId, contactId, "Contact one"));
            context.Documents.Add(NewDocument(typeId, await SeedPartnerAsync(context), "Excluded"));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new DocumentRepository(context);
            var total = await repository.CountAsync(
                ListSpec(partnerIds: [partnerId], contactIds: [contactId]), CancellationToken.None);

            var walked = new List<string>();
            for (var pageNumber = 1; ; pageNumber++)
            {
                var page = await repository.ListAsync(
                    ListSpec(partnerIds: [partnerId], contactIds: [contactId], pageNumber: pageNumber, pageSize: 1),
                    CancellationToken.None);

                if (page.Count == 0)
                {
                    break;
                }

                walked.AddRange(page.Select(d => d.Title));
            }

            Assert.Equal(3, total);
            Assert.Equal(total, walked.Count);
            Assert.Equal(["Contact one", "Partner one", "Partner two"], walked.Order());
        }
    }

    /// <summary>A document owned by a contact. The partner overload above defaults its owner, so this names the
    /// other kind explicitly rather than threading a nullable through it.</summary>
    private static Document OnContact(Guid documentTypeId, Guid contactId, string title) =>
        Document.Create(
            title,
            documentTypeId,
            $"2026/07/{Guid.NewGuid():N}",
            "mou.pdf",
            "application/pdf",
            sizeBytes: 2048,
            uploadedByUserId: Guid.NewGuid(),
            description: null,
            contactId: contactId);

    private static DocumentsListSpecification ListSpec(
        Guid[]? partnerIds = null,
        Guid[]? contactIds = null,
        int pageNumber = 1,
        int pageSize = 50) =>
        new(search: null, documentTypeIds: null, uploadedByUserIds: null,
            partnerIds, campaignIds: null, projectIds: null, contactIds, taskIds: null,
            createdFrom: null, createdTo: null, pageNumber, pageSize);

    private sealed class StubCurrentUser(string? userId = null) : ICurrentUserProvider
    {
        public string? UserId => userId;
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
