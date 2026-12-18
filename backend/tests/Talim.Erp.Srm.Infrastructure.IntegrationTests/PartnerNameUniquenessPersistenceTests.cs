using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Proves the partner name is unique case-insensitively because the DATABASE says so, not because a handler
/// looked first. Every write here goes straight through the DbContext and past the specification on purpose:
/// the pre-write check already works and is not what is being asserted. What is asserted is the guarantee that
/// holds when two writers each check before the other writes, and only the constraint can offer that.
/// <para>
/// A two-transaction concurrency test is deliberately absent, for the reason
/// CatalogueNameUniquenessPersistenceTests already gives: it would be slow and flaky and would assert
/// PostgreSQL's isolation behaviour rather than this schema's constraint.
/// </para>
/// </summary>
public sealed class PartnerNameUniquenessPersistenceTests : IAsyncLifetime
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

    [Fact]
    public async Task Partners_reject_a_name_differing_only_in_case()
    {
        await using var context = CreateContext();
        var ngo = PartnerType.Create("NGO");
        context.PartnerTypes.Add(ngo);
        await context.SaveChangesAsync();

        context.Partners.Add(PartnerAggregate.Create(
            "Mixed Case Partner", PartnerTestData.DefaultNow, ngo.Id, EmailAddress.Create("a@acme.org"), null, null));
        await context.SaveChangesAsync();

        context.Partners.Add(PartnerAggregate.Create(
            "mixed case partner", PartnerTestData.DefaultNow, ngo.Id, EmailAddress.Create("b@acme.org"), null, null));

        await Assert.ThrowsAnyAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task Partners_accept_two_names_that_differ_beyond_case()
    {
        await using var context = CreateContext();
        var ngo = PartnerType.Create("NGO");
        context.PartnerTypes.Add(ngo);
        await context.SaveChangesAsync();

        context.Partners.Add(PartnerAggregate.Create(
            "Acme Relief", PartnerTestData.DefaultNow, ngo.Id, EmailAddress.Create("a@acme.org"), null, null));
        context.Partners.Add(PartnerAggregate.Create(
            "Acme Relief International", PartnerTestData.DefaultNow, ngo.Id, EmailAddress.Create("b@acme.org"), null, null));

        await context.SaveChangesAsync();

        Assert.Equal(2, await context.Partners.CountAsync());
    }
}
