using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;
using Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Commands.UpdateDocumentType;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using TagAggregate = Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates.Tag;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Proves that case-insensitive catalogue name uniqueness is enforced by the database, not only checked by the
/// application before it writes (`catalogues`).
/// <para>
/// Every write here goes straight through the <c>DbContext</c>, deliberately. Going through the handlers would
/// exercise the pre-write check — which already worked, and is not what was missing. What was missing is a
/// guarantee that holds when two writers each check before the other writes, and the only thing that can offer
/// that is the constraint. So the constraint is what gets asserted, by handing it the pair the check would
/// have caught.
/// </para>
/// <para>
/// Same instrument the module already uses for constraints no code path exercises:
/// <c>NotePersistenceTests.A_task_cannot_be_deleted_out_from_under_a_note</c> deletes a task directly and
/// expects <c>DbUpdateException</c>, because nothing in the application offers that deletion either.
/// </para>
/// <para>
/// A two-transaction concurrency test is deliberately absent. It would be slow and flaky, and it would be
/// asserting PostgreSQL's isolation behaviour rather than this schema's constraint.
/// </para>
/// </summary>
public sealed class CatalogueNameUniquenessPersistenceTests : IAsyncLifetime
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

    /// <summary>Writes the two rows the seeder produces and asserts the database refuses the pair. Each row is
    /// saved separately so the rejection is the constraint answering the second write, not EF batching two
    /// inserts it never sent.</summary>
    private async Task AssertRejectsCaseDuplicateAsync(Func<SrmDbContext, string, object> create)
    {
        await using var context = CreateContext();

        context.Add(create(context, "Mixed Case Name"));
        await context.SaveChangesAsync();

        context.Add(create(context, "mixed case name"));
        await Assert.ThrowsAnyAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public Task CampaignTypes_reject_a_name_differing_only_in_case() =>
        AssertRejectsCaseDuplicateAsync((_, name) => CampaignType.Create(name, TestCatalogueCode.Next()));

    [Fact]
    public Task Countries_reject_a_name_differing_only_in_case() =>
        AssertRejectsCaseDuplicateAsync((_, name) => Country.Create(name, TestCatalogueCode.Next()));

    [Fact]
    public Task DocumentTypes_reject_a_name_differing_only_in_case() =>
        AssertRejectsCaseDuplicateAsync((_, name) => DocumentType.Create(name));

    [Fact]
    public Task Languages_reject_a_name_differing_only_in_case() =>
        AssertRejectsCaseDuplicateAsync((_, name) => Language.Create(name));

    [Fact]
    public Task PartnerTypes_reject_a_name_differing_only_in_case() =>
        AssertRejectsCaseDuplicateAsync((_, name) => PartnerType.Create(name));

    [Fact]
    public Task ProgramAreas_reject_a_name_differing_only_in_case() =>
        AssertRejectsCaseDuplicateAsync((_, name) => ProgramArea.Create(name));

    [Fact]
    public Task ProjectTypes_reject_a_name_differing_only_in_case() =>
        AssertRejectsCaseDuplicateAsync((_, name) => ProjectType.Create(name));

    [Fact]
    public Task RedFlags_reject_a_name_differing_only_in_case() =>
        AssertRejectsCaseDuplicateAsync((_, name) => RedFlag.Create(name));

    [Fact]
    public Task Tags_reject_a_name_differing_only_in_case() =>
        AssertRejectsCaseDuplicateAsync((_, name) => TagAggregate.Create(name));

    [Fact]
    public Task TaskTypes_reject_a_name_differing_only_in_case() =>
        AssertRejectsCaseDuplicateAsync((_, name) => TaskType.Create(name));

    // ── The scoped catalogue, both halves ─────────────────────────────────────

    /// <summary>Within one partner type the rule applies exactly as it does elsewhere.</summary>
    [Fact]
    public async Task AssessmentCriteria_reject_a_name_differing_only_in_case_under_one_partner_type()
    {
        await using var context = CreateContext();
        var partnerTypeId = await SeedPartnerTypeAsync(context);

        context.AssessmentCriteria.Add(AssessmentCriterion.Create(partnerTypeId, "Communication"));
        await context.SaveChangesAsync();

        context.AssessmentCriteria.Add(AssessmentCriterion.Create(partnerTypeId, "communication"));
        await Assert.ThrowsAnyAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    /// <summary>The other half, and the one a table-wide index would have broken: the scope is the partner
    /// type, so the same two spellings are free to coexist under different ones. Fixing the case sensitivity
    /// must not quietly widen what the rule covers.</summary>
    [Fact]
    public async Task AssessmentCriteria_allow_the_same_names_under_different_partner_types()
    {
        await using var context = CreateContext();
        var ngo = await SeedPartnerTypeAsync(context);
        var government = await SeedPartnerTypeAsync(context);

        context.AssessmentCriteria.Add(AssessmentCriterion.Create(ngo, "Communication"));
        context.AssessmentCriteria.Add(AssessmentCriterion.Create(government, "communication"));

        await context.SaveChangesAsync();
        Assert.Equal(2, await context.AssessmentCriteria.CountAsync());
    }

    // ── The mechanism stays invisible ─────────────────────────────────────────

    /// <summary>The uniqueness rule is about which names may coexist, never about how one is displayed. A
    /// curator who types `MoU` reads back `MoU`; the lowercased value exists only to be indexed.</summary>
    [Fact]
    public async Task A_stored_name_keeps_the_casing_it_was_written_with()
    {
        await using (var context = CreateContext())
        {
            context.DocumentTypes.Add(DocumentType.Create("MoU"));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var stored = await context.DocumentTypes.SingleAsync();
            Assert.Equal("MoU", stored.Name);
        }
    }

    /// <summary>A catalogue whose key is canonicalised before storage needs no second mechanism, and did not
    /// get one. `Currency.Create` upper-cases the code, so the two spellings never reach the database as
    /// different values — the plain unique index on it is already the rule.</summary>
    [Fact]
    public async Task A_canonicalised_code_collides_on_the_plain_index()
    {
        await using var context = CreateContext();

        var code = TestCatalogueCode.Next();
        context.Currencies.Add(Currency.Create(code.ToLowerInvariant(), "Test Shilling"));
        await context.SaveChangesAsync();

        context.Currencies.Add(Currency.Create(code, "Test Shilling Again"));
        await Assert.ThrowsAnyAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    /// <summary>
    /// The constraint is a backstop, not the caller's experience. A duplicate that arrives on its own is still
    /// caught by the handler's pre-write check and still comes back as a validation error naming the field —
    /// the constraint underneath is never what the caller sees.
    /// <para>
    /// This is the test that would fail if someone later removed the application check as redundant now that
    /// the database enforces the rule: the `400` would become a `DbUpdateException` surfacing as a `500`.
    /// </para>
    /// </summary>
    [Fact]
    public async Task Renaming_onto_an_existing_name_in_another_casing_is_a_validation_error_not_a_violation()
    {
        Guid targetId;

        await using (var context = CreateContext())
        {
            var existing = DocumentType.Create("MoU");
            var target = DocumentType.Create("Registration Certificate");
            context.DocumentTypes.AddRange(existing, target);
            await context.SaveChangesAsync();
            targetId = target.Id;
        }

        await using (var context = CreateContext())
        {
            var handler = new UpdateDocumentTypeCommandHandler(new DocumentTypeRepository(context));

            var result = await handler.Handle(
                new UpdateDocumentTypeCommand(targetId, "mou", null, IsActive: true), CancellationToken.None);

            Assert.Equal(ResultStatus.Invalid, result.Status);
            Assert.Contains(result.ValidationErrors, e => e.Identifier == "Name");
        }
    }

    private static async Task<Guid> SeedPartnerTypeAsync(SrmDbContext context)
    {
        var partnerType = PartnerType.Create($"Type-{Guid.NewGuid():N}");
        context.PartnerTypes.Add(partnerType);
        await context.SaveChangesAsync();
        return partnerType.Id;
    }
}
