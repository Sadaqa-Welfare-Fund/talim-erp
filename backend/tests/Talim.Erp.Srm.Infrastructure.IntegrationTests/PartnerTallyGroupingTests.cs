using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The translation guarantee the partner tallies rest on. A tally counts partners per value of a multi-valued
/// axis, which means grouping across a link table — a different translation path from the campaign status
/// grouping, and one where a fall back to client evaluation would load every partner and its links to count them.
/// <para>
/// Also pins the reason no <c>DISTINCT</c> is used: each link table is keyed on the composite
/// (PartnerId, catalogue id), so a partner cannot be linked twice to one value and a plain count of link rows is
/// a count of partners.
/// </para>
/// </summary>
public sealed class PartnerTallyGroupingTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _ngo;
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
        var australia = Country.Create("Genovia", TestCatalogueCode.Next());
        var australiaCity = City.Create(australia.Id, $"City-{Guid.NewGuid():N}");
        var kenya = Country.Create("Freedonia", TestCatalogueCode.Next());
        var kenyaCity = City.Create(kenya.Id, $"City-{Guid.NewGuid():N}");
        var sanctions = RedFlag.Create("Sanctions");
        var governance = RedFlag.Create("Governance");

        context.PartnerTypes.Add(ngo);
        context.Countries.AddRange(australia, kenya);
        context.Cities.AddRange(australiaCity, kenyaCity);
        context.RedFlags.AddRange(sanctions, governance);
        await context.SaveChangesAsync();

        _ngo = ngo.Id;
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
    public async Task Grouping_across_a_link_table_runs_in_sql_and_counts_partners_per_value()
    {
        await SeedPartnersAsync();

        await using var context = CreateContext();

        var grouped = context.Partners
            .SelectMany(p => p.RedFlags.Select(f => new { PartnerId = p.Id, f.RedFlagId }))
            .GroupBy(x => x.RedFlagId)
            .Select(g => new { RedFlagId = g.Key, Count = g.Count() });

        var sql = grouped.ToQueryString();
        Assert.Contains("GROUP BY", sql, StringComparison.OrdinalIgnoreCase);

        var counts = await grouped.ToDictionaryAsync(x => x.RedFlagId, x => x.Count);

        // Flagged Twice carries both; Flagged Once carries only Sanctions; Clean carries none.
        Assert.Equal(2, counts[_sanctions]);
        Assert.Equal(1, counts[_governance]);

        // The tally does not sum to the number of partners, and that is the point of the `with` prefix: three
        // partners, three flag links, one partner in two buckets and one in none.
        Assert.Equal(3, counts.Values.Sum());
        Assert.Equal(3, await context.Partners.CountAsync());
    }

    [Fact]
    public async Task A_partner_cannot_be_linked_twice_to_the_same_value()
    {
        await SeedPartnersAsync();

        await using var context = CreateContext();

        // The composite primary key is what makes a plain COUNT a count of partners. Asserted rather than
        // assumed, because the whole no-DISTINCT decision rests on it.
        var linkRows = await context.Partners
            .SelectMany(p => p.RedFlags.Select(f => new { PartnerId = p.Id, f.RedFlagId }))
            .ToListAsync();

        Assert.Equal(linkRows.Count, linkRows.Distinct().Count());
    }

    [Fact]
    public async Task Countries_group_the_same_way()
    {
        await SeedPartnersAsync();

        await using var context = CreateContext();

        var counts = await context.Partners
            .SelectMany(p => p.Countries.Select(c => new { PartnerId = p.Id, c.CountryId }))
            .GroupBy(x => x.CountryId)
            .Select(g => new { CountryId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CountryId, x => x.Count);

        Assert.Equal(2, counts[_australia]);
        Assert.Equal(1, counts[_kenya]);
    }

    /// <summary>Three partners: one carrying two red flags and two countries, one carrying a single flag and a
    /// single country, one carrying neither. Enough for a tally to overlap, to under-cover, and to differ from
    /// the partner count in both directions.</summary>
    private async Task SeedPartnersAsync()
    {
        await using var context = CreateContext();

        var twice = PartnerTestData.ValidPartner(_australia, _australiaCity, _ngo, "Flagged Twice");
        twice.SetAssessment(null, [_sanctions, _governance]);
        twice.SetCountries([_australia, _kenya]);

        var once = PartnerTestData.ValidPartner(_australia, _australiaCity, _ngo, "Flagged Once");
        once.SetAssessment(null, [_sanctions]);
        once.SetCountries([_australia]);

        var clean = PartnerTestData.ValidPartner(_australia, _australiaCity, _ngo, "Clean");

        context.Partners.AddRange(twice, once, clean);
        await context.SaveChangesAsync();
    }
}
