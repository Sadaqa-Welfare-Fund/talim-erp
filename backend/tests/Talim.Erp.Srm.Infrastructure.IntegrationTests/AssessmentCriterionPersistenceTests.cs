using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Specifications;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The AssessmentCriteria table against real Postgres. Everything interesting here is the parent link, which
/// no other catalogue has: uniqueness is composite rather than global, the FK refuses to let a partner type
/// be deleted out from under its criteria, and the list specification's filters have to translate.
/// </summary>
public sealed class AssessmentCriterionPersistenceTests : IAsyncLifetime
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

    private static async Task<PartnerType> SeedPartnerTypeAsync(SrmDbContext context, string name)
    {
        var type = PartnerType.Create(name);
        context.PartnerTypes.Add(type);
        await context.SaveChangesAsync();
        return type;
    }

    /// <summary>The reason the unique index is composite: the same criterion name has to be creatable under
    /// more than one partner type, as two independent rows.</summary>
    [Fact]
    public async Task Same_name_persists_under_two_partner_types()
    {
        await using var context = CreateContext();
        var ngo = await SeedPartnerTypeAsync(context, $"NGO {Guid.NewGuid():N}");
        var agency = await SeedPartnerTypeAsync(context, $"Agency {Guid.NewGuid():N}");

        context.AssessmentCriteria.AddRange(
            AssessmentCriterion.Create(ngo.Id, "Communication"),
            AssessmentCriterion.Create(agency.Id, "Communication"));

        await context.SaveChangesAsync();

        var stored = await context.AssessmentCriteria
            .Where(c => c.Name == "Communication" && (c.PartnerTypeId == ngo.Id || c.PartnerTypeId == agency.Id))
            .ToListAsync();

        Assert.Equal(2, stored.Count);
        Assert.Contains(stored, c => c.PartnerTypeId == ngo.Id);
        Assert.Contains(stored, c => c.PartnerTypeId == agency.Id);
    }

    [Fact]
    public async Task Same_name_twice_under_one_partner_type_violates_the_index()
    {
        await using var context = CreateContext();
        var ngo = await SeedPartnerTypeAsync(context, $"NGO {Guid.NewGuid():N}");

        context.AssessmentCriteria.Add(AssessmentCriterion.Create(ngo.Id, "Distribution"));
        await context.SaveChangesAsync();

        context.AssessmentCriteria.Add(AssessmentCriterion.Create(ngo.Id, "Distribution"));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    /// <summary>
    /// Restrict, not cascade: deleting a partner type would take its criteria — and the ratings recorded
    /// against them — with it, so the database refuses. The delete runs in a fresh context on purpose. With the
    /// criterion tracked, EF severs the required relationship client-side and throws
    /// <see cref="InvalidOperationException"/> before any SQL is sent, which would prove nothing about the
    /// constraint; untracked, the DELETE reaches Postgres and the FK rejects it.
    /// </summary>
    [Fact]
    public async Task Deleting_a_partner_type_that_has_criteria_is_refused()
    {
        Guid ngoId;

        await using (var context = CreateContext())
        {
            var ngo = await SeedPartnerTypeAsync(context, $"NGO {Guid.NewGuid():N}");
            ngoId = ngo.Id;

            context.AssessmentCriteria.Add(AssessmentCriterion.Create(ngo.Id, "Governance"));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var ngo = await context.PartnerTypes.SingleAsync(t => t.Id == ngoId);
            context.PartnerTypes.Remove(ngo);

            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
            Assert.Contains("FK_AssessmentCriteria_PartnerTypes_PartnerTypeId", exception.InnerException?.Message);
        }
    }

    [Fact]
    public async Task List_specification_filters_by_partner_type_and_active_state()
    {
        Guid ngoId;
        Guid agencyId;

        await using (var context = CreateContext())
        {
            var ngo = await SeedPartnerTypeAsync(context, $"NGO {Guid.NewGuid():N}");
            var agency = await SeedPartnerTypeAsync(context, $"Agency {Guid.NewGuid():N}");
            ngoId = ngo.Id;
            agencyId = agency.Id;

            var retired = AssessmentCriterion.Create(ngo.Id, "Zeta retired");
            retired.Update("Zeta retired", isActive: false);

            context.AssessmentCriteria.AddRange(
                AssessmentCriterion.Create(ngo.Id, "Alpha"),
                retired,
                AssessmentCriterion.Create(agency.Id, "Beta"));

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new AssessmentCriterionRepository(context);

            var forNgo = await repository.ListAsync(
                new AssessmentCriteriaListSpecification(ngoId, activeOnly: null), CancellationToken.None);
            Assert.Equal(["Alpha", "Zeta retired"], forNgo.Select(c => c.Name));

            var activeForNgo = await repository.ListAsync(
                new AssessmentCriteriaListSpecification(ngoId, activeOnly: true), CancellationToken.None);
            Assert.Equal(["Alpha"], activeForNgo.Select(c => c.Name));

            var forAgency = await repository.ListAsync(
                new AssessmentCriteriaListSpecification(agencyId, activeOnly: null), CancellationToken.None);
            Assert.Equal(["Beta"], forAgency.Select(c => c.Name));

            // Unfiltered spans every partner type and keeps the retired rows.
            var all = await repository.ListAsync(
                new AssessmentCriteriaListSpecification(partnerTypeId: null, activeOnly: null),
                CancellationToken.None);
            Assert.Contains(all, c => c.PartnerTypeId == ngoId);
            Assert.Contains(all, c => c.PartnerTypeId == agencyId);
            Assert.Contains(all, c => !c.IsActive);
        }
    }

    /// <summary>The by-name check is scoped: it must not report a collision against another type's criterion
    /// of the same name, which is exactly what a name-only lookup would have done.</summary>
    [Fact]
    public async Task By_name_specification_is_scoped_to_its_partner_type()
    {
        Guid ngoId;
        Guid agencyId;

        await using (var context = CreateContext())
        {
            var ngo = await SeedPartnerTypeAsync(context, $"NGO {Guid.NewGuid():N}");
            var agency = await SeedPartnerTypeAsync(context, $"Agency {Guid.NewGuid():N}");
            ngoId = ngo.Id;
            agencyId = agency.Id;

            context.AssessmentCriteria.Add(AssessmentCriterion.Create(ngo.Id, "Communication"));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new AssessmentCriterionRepository(context);

            var underNgo = await repository.FirstOrDefaultAsync(
                new AssessmentCriterionByNameSpecification(ngoId, "  COMMUNICATION  "), CancellationToken.None);
            Assert.NotNull(underNgo);

            var underAgency = await repository.FirstOrDefaultAsync(
                new AssessmentCriterionByNameSpecification(agencyId, "Communication"), CancellationToken.None);
            Assert.Null(underAgency);
        }
    }
}
