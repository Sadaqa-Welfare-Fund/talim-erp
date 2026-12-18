using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Proves <c>IPartnerRepository.IsAssignableToNewProjectsAsync</c> translates to SQL and answers the usability gate
/// against real Postgres — the SmartEnum status comparison and the approval flag together, per partner.
/// </summary>
public sealed class PartnerAssignabilityPersistenceTests : IAsyncLifetime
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
    public async Task Only_an_active_approved_partner_is_assignable()
    {
        Guid draftApproved, active, activeApproved, suspended;

        await using (var context = CreateContext())
        {
            var country = Country.Create("Genovia", TestCatalogueCode.Next());
            var city = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
            var type = PartnerType.Create("NGO");
            context.Countries.Add(country);
            context.Cities.Add(city);
            context.PartnerTypes.Add(type);

            PartnerAggregate Make(string name, PartnerStatus status, bool approve)
            {
                var p = PartnerTestData.ValidPartner(country.Id, city.Id, type.Id, name, Now, status);
                if (approve)
                {
                    p.ApproveForNewProjects(Now, Guid.NewGuid(), reason: null);
                }
                context.Partners.Add(p);
                return p;
            }

            draftApproved = Make("Draft Approved", PartnerStatus.Draft, approve: true).Id;
            active = Make("Active Only", PartnerStatus.Active, approve: false).Id;
            activeApproved = Make("Active Approved", PartnerStatus.Active, approve: true).Id;
            var toSuspend = Make("Later Suspended", PartnerStatus.Active, approve: true);
            toSuspend.Suspend(Now);
            suspended = toSuspend.Id;

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new PartnerRepository(context);

            Assert.False(await repository.IsAssignableToNewProjectsAsync(draftApproved, CancellationToken.None));
            Assert.False(await repository.IsAssignableToNewProjectsAsync(active, CancellationToken.None));
            Assert.True(await repository.IsAssignableToNewProjectsAsync(activeApproved, CancellationToken.None));
            Assert.False(await repository.IsAssignableToNewProjectsAsync(suspended, CancellationToken.None));
            Assert.False(await repository.IsAssignableToNewProjectsAsync(Guid.NewGuid(), CancellationToken.None));
        }
    }
}
