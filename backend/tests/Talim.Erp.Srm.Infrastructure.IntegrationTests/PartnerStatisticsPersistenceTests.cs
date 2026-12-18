using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The partner statistics against real Postgres: the scalars, the four partitions and the two tallies, and the
/// arithmetic that holds between them — partitions sum to the total, tallies do not, and the two ways of counting
/// red flags agree with each other.
/// </summary>
public sealed class PartnerStatisticsPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _ngo;
    private Guid _foundation;
    private Guid _australia;
    private Guid _australiaCity;
    private Guid _kenya;
    private Guid _sanctions;
    private Guid _governance;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var ngo = PartnerType.Create("NGO");
        var foundation = PartnerType.Create("Foundation");
        var australia = Country.Create("Genovia", TestCatalogueCode.Next());
        var australiaCity = City.Create(australia.Id, $"City-{Guid.NewGuid():N}");
        var kenya = Country.Create("Freedonia", TestCatalogueCode.Next());
        var kenyaCity = City.Create(kenya.Id, $"City-{Guid.NewGuid():N}");
        var sanctions = RedFlag.Create("Sanctions");
        var governance = RedFlag.Create("Governance");

        context.PartnerTypes.AddRange(ngo, foundation);
        context.Countries.AddRange(australia, kenya);
        context.Cities.AddRange(australiaCity, kenyaCity);
        context.RedFlags.AddRange(sanctions, governance);
        await context.SaveChangesAsync();

        _ngo = ngo.Id;
        _foundation = foundation.Id;
        _australia = australia.Id;
        _australiaCity = australiaCity.Id;
        _kenya = kenya.Id;
        _sanctions = sanctions.Id;
        _governance = governance.Id;
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    [Fact]
    public async Task An_empty_module_reports_zeros_rather_than_failing()
    {
        // The scalars come from a group on a constant, and an empty table produces no group at all. Worth its own
        // test: a fresh environment is exactly where this would first be seen, and a null there would surface as
        // a 500 on an endpoint that should say "nothing yet".
        await using var context = CreateContext();
        var counts = await new PartnerRepository(context).GetStatisticsAsync(CancellationToken.None);

        Assert.Equal(0, counts.Total);
        Assert.Equal(0, counts.Flagged);
        Assert.Equal(0, counts.MouSigned);
        Assert.Equal(0, counts.ApprovedForNewProjects);
        Assert.Empty(counts.ByStatus);
        Assert.Empty(counts.WithRedFlag);
    }

    [Fact]
    public async Task Partitions_sum_to_the_total_and_tallies_do_not()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new PartnerRepository(context).GetStatisticsAsync(CancellationToken.None);

        Assert.Equal(4, counts.Total);
        Assert.Equal(counts.Total, counts.ByStatus.Values.Sum());
        Assert.Equal(counts.Total, counts.ByRiskLevel.Values.Sum());
        Assert.Equal(counts.Total, counts.ByDueDiligenceStatus.Values.Sum());
        Assert.Equal(counts.Total, counts.ByType.Values.Sum());

        // Three flag links across two partners: above nothing in particular, and deliberately not equal to the
        // total. A tally that happened to equal it would make this test pass by coincidence.
        Assert.Equal(3, counts.WithRedFlag.Values.Sum());
        Assert.NotEqual(counts.Total, counts.WithRedFlag.Values.Sum());

        // Three country links across three partners, one partner with none: the tally lands below the total.
        Assert.Equal(3, counts.WithOperatingCountry.Values.Sum());
    }

    [Fact]
    public async Task The_axes_carry_the_values_in_use()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new PartnerRepository(context).GetStatisticsAsync(CancellationToken.None);

        Assert.Equal(2, counts.ByStatus[PartnerStatus.Draft]);
        Assert.Equal(1, counts.ByStatus[PartnerStatus.Active]);
        Assert.Equal(1, counts.ByStatus[PartnerStatus.Suspended]);

        Assert.Equal(2, counts.ByRiskLevel[RiskLevel.High]);
        Assert.Equal(1, counts.ByDueDiligenceStatus[DueDiligenceStatus.Approved]);

        Assert.Equal(3, counts.ByType[_ngo]);
        Assert.Equal(1, counts.ByType[_foundation]);

        // Only values in use come back — seeding the empty members of a closed axis is the response's job.
        Assert.False(counts.ByStatus.ContainsKey(PartnerStatus.Archived));
        Assert.False(counts.ByRiskLevel.ContainsKey(RiskLevel.Critical));
    }

    [Fact]
    public async Task Flagged_counts_partners_while_the_tally_counts_pairs()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new PartnerRepository(context).GetStatisticsAsync(CancellationToken.None);

        // Two partners carry flags — one of them carries two — so `flagged` is 2 while the tally sums to 3.
        Assert.Equal(2, counts.Flagged);
        Assert.Equal(2, counts.WithRedFlag[_sanctions]);
        Assert.Equal(1, counts.WithRedFlag[_governance]);
        Assert.True(counts.Flagged <= counts.WithRedFlag.Values.Sum());
    }

    [Fact]
    public async Task Approval_and_due_diligence_are_reported_independently()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new PartnerRepository(context).GetStatisticsAsync(CancellationToken.None);

        // The seeded "Revoked" partner holds an Approved due diligence with its approval revoked — the case that
        // exists precisely because these are two different facts.
        Assert.Equal(1, counts.ByDueDiligenceStatus[DueDiligenceStatus.Approved]);
        Assert.Equal(1, counts.ApprovedForNewProjects);
        Assert.Equal(1, counts.MouSigned);
    }

    [Fact]
    public async Task A_deactivated_red_flag_still_counts()
    {
        await SeedAsync();

        await using (var context = CreateContext())
        {
            var flag = await context.RedFlags.SingleAsync(f => f.Id == _governance);
            flag.Deactivate();
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var counts = await new PartnerRepository(context).GetStatisticsAsync(CancellationToken.None);

            // A retired catalogue row that partners still reference reads back like any other reference to one.
            Assert.Equal(1, counts.WithRedFlag[_governance]);
        }
    }

    [Fact]
    public async Task A_deleted_partner_counts_nowhere()
    {
        await SeedAsync();

        await using (var context = CreateContext())
        {
            var doomed = await context.Partners.SingleAsync(p => p.Name == "Clean Draft");
            context.Partners.Remove(doomed);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var counts = await new PartnerRepository(context).GetStatisticsAsync(CancellationToken.None);

            // Partner is audited rather than soft-deletable, so the row is gone and no filter is involved.
            Assert.Equal(3, counts.Total);
            Assert.Equal(counts.Total, counts.ByStatus.Values.Sum());
        }
    }

    /// <summary>
    /// Four partners, chosen so every relationship under test is observable:
    /// <list type="bullet">
    /// <item><description><b>Flagged Twice</b> — Draft, High risk, NGO, two red flags, two countries.</description></item>
    /// <item><description><b>Revoked</b> — Active, High risk, NGO, one red flag, one country, MoU signed, due
    /// diligence Approved, approval granted then revoked.</description></item>
    /// <item><description><b>Approved</b> — Suspended, Medium risk, Foundation, no flags, no countries, approved
    /// for new projects.</description></item>
    /// <item><description><b>Clean Draft</b> — Draft, Low risk, NGO, nothing else.</description></item>
    /// </list>
    /// </summary>
    private async Task SeedAsync()
    {
        await using var context = CreateContext();

        var twice = PartnerTestData.ValidPartner(_australia, _australiaCity, _ngo, "Flagged Twice");
        twice.SetAssessmentScore(2.00m, Now);
        twice.SetAssessment(null, [_sanctions, _governance]);
        twice.SetCountries([_australia, _kenya]);

        var revoked = PartnerTestData.ValidPartner(_australia, _australiaCity, _ngo, "Revoked", status: PartnerStatus.Active);
        revoked.SetAssessmentScore(2.00m, Now);
        revoked.SetAssessment(null, [_sanctions]);
        revoked.SetCountries([_australia]);
        revoked.SetDueDiligenceStatus(DueDiligenceStatus.Approved, Now, null);
        revoked.SignMou(Now, null);
        revoked.ApproveForNewProjects(Now, null, "vetted");
        revoked.RevokeApprovalForNewProjects(Now, null, "sanctions review");

        var approved = PartnerTestData.ValidPartner(_australia, _australiaCity, _foundation, "Approved", status: PartnerStatus.Active);
        approved.SetAssessmentScore(3.00m, Now);
        approved.ApproveForNewProjects(Now, null, "vetted");
        approved.Suspend(Now);

        var clean = PartnerTestData.ValidPartner(_australia, _australiaCity, _ngo, "Clean Draft");
        clean.SetAssessmentScore(4.00m, Now);

        context.Partners.AddRange(twice, revoked, approved, clean);
        await context.SaveChangesAsync();
    }
}
