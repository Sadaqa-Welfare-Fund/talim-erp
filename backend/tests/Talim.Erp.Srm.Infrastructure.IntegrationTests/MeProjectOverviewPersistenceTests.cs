using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The project-scoped "me" overview against real Postgres: it counts only the caller's own projects and
/// surfaces the next ones reaching their end date, mirroring <see cref="ProjectStatisticsPersistenceTests"/>'s
/// fixture pattern (this class owns its own container — no shared collection fixture).
/// </summary>
public sealed class MeProjectOverviewPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Created = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>The instant every assertion is made at. Fixed, so the counts do not depend on when the suite
    /// runs — the whole point of the repository taking the instant as a parameter.</summary>
    private static readonly DateTimeOffset Now = new(2026, 8, 14, 0, 0, 0, TimeSpan.Zero);

    private static readonly Guid Me = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Other = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _projectType;
    private Guid _country;
    private Guid _campaign;
    private Guid _partner;
    private Guid _currency;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var projectType = ProjectType.Create("Relief");
        var country = Country.Create("Freedonia", TestCatalogueCode.Next());
        var city = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var currency = Currency.Create(TestCatalogueCode.Next(), "US Dollar");
        var campaignType = CampaignType.Create("Fundraising", TestCatalogueCode.Next());
        var partnerType = PartnerType.Create("NGO");

        context.ProjectTypes.Add(projectType);
        context.Countries.Add(country);
        context.Cities.Add(city);
        context.Currencies.Add(currency);
        context.CampaignTypes.Add(campaignType);
        context.PartnerTypes.Add(partnerType);
        await context.SaveChangesAsync();

        var campaign = Campaign.Create(
            "Winter Appeal", Created, campaignType.Id,
            CampaignPeriod.Create(Created, Created.AddMonths(6)));
        var partner = PartnerTestData.ValidPartner(country.Id, city.Id, partnerType.Id, "Acme Relief");
        context.Campaigns.Add(campaign);
        context.Partners.Add(partner);
        await context.SaveChangesAsync();

        _projectType = projectType.Id;
        _country = country.Id;
        _currency = currency.Id;
        _campaign = campaign.Id;
        _partner = partner.Id;
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    [Fact]
    public async Task Counts_only_my_projects_and_surfaces_the_next_ending()
    {
        await using (var context = CreateContext())
        {
            // Mine, InProgress, ends in 4 days -> Total + Active + DueSoon.
            var dueSoonProject = NewProject(
                "Due Soon", "2026-RAM-KEN-01", Me, ProjectPeriod.Create(Created, Now.AddDays(4)));
            Start(dueSoonProject);

            // Mine, InProgress, ended yesterday -> Total + Active + Delayed (not DueSoon).
            var delayedProject = NewProject(
                "Delayed", "2026-RAM-KEN-02", Me, ProjectPeriod.Create(Created, Now.AddDays(-1)));
            Start(delayedProject);

            // Mine, Completed, ends in 3 days -> Total only (terminal: not Active, not DueSoon).
            var completedProject = NewProject(
                "Completed", "2026-RAM-KEN-03", Me, ProjectPeriod.Create(Created, Now.AddDays(3)));
            Start(completedProject);
            completedProject.Complete(Created);

            // Mine, InProgress, ongoing (no end) -> Total + Active (EndDate null: never DueSoon).
            var ongoingProject = NewProject(
                "Ongoing", "2026-RAM-KEN-04", Me, ProjectPeriod.Create(Created, null));
            Start(ongoingProject);

            // Other manager, ends in 2 days -> excluded entirely.
            var otherProject = NewProject(
                "Not Mine", "2026-RAM-KEN-05", Other, ProjectPeriod.Create(Created, Now.AddDays(2)));
            Start(otherProject);

            context.Projects.AddRange(
                dueSoonProject, delayedProject, completedProject, ongoingProject, otherProject);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var sut = new ProjectRepository(context);
            var result = await sut.GetMineOverviewAsync(Me, Now, Now.AddDays(7), 5, CancellationToken.None);

            Assert.Equal(4, result.Total);
            Assert.Equal(3, result.Active);
            Assert.Equal(1, result.Delayed);
            Assert.Equal(1, result.DueSoonCount);
            Assert.Single(result.DueSoon);
            Assert.Equal("Due Soon", result.DueSoon[0].Title);
            Assert.Equal(Now.AddDays(4), result.DueSoon[0].EndDate);
            Assert.Equal(ProjectStatus.InProgress.Name, result.DueSoon[0].Status);
        }
    }

    private ProjectAggregate NewProject(
        string title, string code, Guid managerUserId, ProjectPeriod period) =>
        ProjectAggregate.Create(
            title, code, 2026, 1, Created, _projectType, _campaign, _partner, _country, period,
            ProjectPriority.High, _currency, 1.5m, managerUserId: managerUserId);

    /// <summary>Draft → Proposal → Planned → InProgress, the only route to a live project.</summary>
    private static void Start(ProjectAggregate project)
    {
        project.Submit(Created);
        project.Approve(Guid.NewGuid(), Created);
        project.Start(Created);
    }
}
