using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Catalogues.Countries;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Partners;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Proves the governance audit columns round-trip through real Postgres: approval gate + actor/timestamp/
/// reason, MoU signature, and due-diligence status.
/// </summary>
public sealed class PartnerGovernancePersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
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
    public async Task Governance_Actions_RoundTrip()
    {
        var actor = Guid.NewGuid();
        Guid id;

        await using (var context = CreateContext())
        {
            var au = Country.Create("Genovia", TestCatalogueCode.Next());
            var auCity = City.Create(au.Id, $"City-{Guid.NewGuid():N}");
            var ngo = PartnerType.Create("NGO");
            context.Countries.Add(au);
            context.Cities.Add(auCity);
            context.PartnerTypes.Add(ngo);
            var partner = PartnerTestData.ValidPartner(au.Id, auCity.Id, ngo.Id, "Acme Relief", Now);
            context.Partners.Add(partner);
            await context.SaveChangesAsync();
            id = partner.Id;
        }

        await using (var context = CreateContext())
        {
            var partner = await context.Partners.FirstAsync(p => p.Id == id);
            partner.ApproveForNewProjects(Now, actor, "Board approved");
            partner.SignMou(Now, actor);
            partner.SetDueDiligenceStatus(DueDiligenceStatus.Approved, Now, actor);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var loaded = await context.Partners.FirstAsync(p => p.Id == id);

            Assert.True(loaded.ApprovedForNewProjects);
            Assert.Equal(Now, loaded.ApprovedOnUtc);
            Assert.Equal(actor, loaded.ApprovedByUserId);
            Assert.Equal("Board approved", loaded.ApprovalReason);

            Assert.True(loaded.MouSigned);
            Assert.Equal(Now, loaded.MouSignedOnUtc);
            Assert.Equal(actor, loaded.MouSignedByUserId);

            Assert.Equal(DueDiligenceStatus.Approved, loaded.DueDiligenceStatus);
            Assert.Equal(Now, loaded.DueDiligenceChangedOnUtc);
            Assert.Equal(actor, loaded.DueDiligenceChangedByUserId);
        }
    }
}
