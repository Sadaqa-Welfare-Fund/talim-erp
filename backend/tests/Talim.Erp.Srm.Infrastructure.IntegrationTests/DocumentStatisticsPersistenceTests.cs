using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Interceptors;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The document statistics against real Postgres: three partitions — one catalogue-backed, one over a value the
/// system emitted itself, one derived — plus a summed column and the second soft-deletable module's hidden-row
/// scalar.
/// <para>
/// Like the note suites, these contexts attach the SharedKernel interceptors explicitly. Without them
/// <c>Remove()</c> issues a real DELETE and every deletion assertion proves the opposite of what it claims.
/// </para>
/// </summary>
public sealed class DocumentStatisticsPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Created = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _contract;
    private Guid _report;
    private Guid _partner;
    private Guid _campaign;
    private Guid _uploader;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var contract = DocumentType.Create("Contract");
        var report = DocumentType.Create("Report");
        var country = Country.Create("Freedonia", TestCatalogueCode.Next());
        var countryCity = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var partnerType = PartnerType.Create("NGO");
        var campaignType = CampaignType.Create("Fundraising", TestCatalogueCode.Next());

        context.DocumentTypes.AddRange(contract, report);
        context.Countries.Add(country);
        context.Cities.Add(countryCity);
        context.PartnerTypes.Add(partnerType);
        context.CampaignTypes.Add(campaignType);
        await context.SaveChangesAsync();

        var partner = PartnerTestData.ValidPartner(country.Id, countryCity.Id, partnerType.Id, "Acme Relief");
        var campaign = Campaign.Create(
            "Winter Appeal", Created, campaignType.Id, CampaignPeriod.Create(Created, Created.AddMonths(6)));
        context.Partners.Add(partner);
        context.Campaigns.Add(campaign);
        await context.SaveChangesAsync();

        _contract = contract.Id;
        _report = report.Id;
        _partner = partner.Id;
        _campaign = campaign.Id;
        _uploader = Guid.NewGuid();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    /// <summary>Soft delete first, then audit: the interceptor flips the entry from Deleted to Modified, and the
    /// audit stamp has to see a Modified row. That is the order the composition root registers them in.</summary>
    private SrmDbContext CreateContext()
    {
        var user = new StubCurrentUser();
        var clock = new FixedClock(Created);

        return new SrmDbContext(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql(_db.GetConnectionString())
            .AddInterceptors(new SoftDeleteInterceptor(user, clock), new AuditableEntityInterceptor(user, clock))
            .Options);
    }

    [Fact]
    public async Task An_empty_library_reports_zeros_rather_than_failing()
    {
        await using var context = CreateContext();
        var counts = await new DocumentRepository(context).GetStatisticsAsync(CancellationToken.None);

        Assert.Equal(0, counts.Total);
        Assert.Equal(0, counts.Deleted);
        Assert.Equal(0, counts.TotalSizeBytes);
        Assert.Empty(counts.ByType);
        Assert.Empty(counts.ByContentType);
        Assert.Empty(counts.ByOwnerKind);
    }

    [Fact]
    public async Task Every_partition_sums_to_the_total()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new DocumentRepository(context).GetStatisticsAsync(CancellationToken.None);

        Assert.Equal(4, counts.Total);
        Assert.Equal(counts.Total, counts.ByType.Values.Sum());
        Assert.Equal(counts.Total, counts.ByContentType.Values.Sum());
        Assert.Equal(counts.Total, counts.ByOwnerKind.Values.Sum());

        Assert.Equal(3, counts.ByType[_contract]);
        Assert.Equal(1, counts.ByType[_report]);
        Assert.Equal(3, counts.ByOwnerKind[DocumentOwnerKind.Partner]);
        Assert.Equal(1, counts.ByOwnerKind[DocumentOwnerKind.Campaign]);
    }

    [Fact]
    public async Task Content_type_groups_in_sql()
    {
        await SeedAsync();

        await using var context = CreateContext();

        var grouped = context.Documents
            .GroupBy(d => d.ContentType)
            .Select(g => new { ContentType = g.Key, Count = g.Count() });

        // A string-keyed grouping over a plain column is the most ordinary translation there is, which is why it
        // is worth pinning: an axis that quietly fell back to client evaluation would read the whole library to
        // produce a handful of numbers and would look identical from the outside.
        Assert.Contains("GROUP BY", grouped.ToQueryString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Content_type_buckets_on_the_stored_string()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new DocumentRepository(context).GetStatisticsAsync(CancellationToken.None);

        // The key is the MIME string as stored — there is no catalogue behind it and none is wanted.
        Assert.Equal(2, counts.ByContentType["application/pdf"]);
        Assert.Equal(1, counts.ByContentType["image/png"]);
        Assert.Equal(1, counts.ByContentType["text/csv"]);
        Assert.False(counts.ByContentType.ContainsKey("image/jpeg"));
    }

    [Fact]
    public async Task The_size_sum_covers_the_visible_documents()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new DocumentRepository(context).GetStatisticsAsync(CancellationToken.None);

        // 1000 + 2000 + 3000 + 4000
        Assert.Equal(10_000, counts.TotalSizeBytes);
        Assert.Equal(2_500, counts.TotalSizeBytes / counts.Total);
    }

    [Fact]
    public async Task A_deleted_document_leaves_every_number_except_its_own()
    {
        await SeedAsync();

        await using (var context = CreateContext())
        {
            var doomed = await context.Documents.SingleAsync(d => d.Title == "Signed contract");
            context.Documents.Remove(doomed);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var counts = await new DocumentRepository(context).GetStatisticsAsync(CancellationToken.None);

            Assert.Equal(3, counts.Total);
            Assert.Equal(1, counts.Deleted);
            // Its 1000 bytes go with it: the sum describes the browsable library, not the storage bill.
            Assert.Equal(9_000, counts.TotalSizeBytes);
            Assert.Equal(2, counts.ByType[_contract]);

            // The invariant the hidden-row rule exists to protect.
            Assert.Equal(counts.Total, counts.ByType.Values.Sum());
            Assert.Equal(counts.Total, counts.ByContentType.Values.Sum());
            Assert.Equal(counts.Total, counts.ByOwnerKind.Values.Sum());
        }
    }

    [Fact]
    public async Task The_row_survives_deletion()
    {
        await SeedAsync();

        await using (var context = CreateContext())
        {
            var doomed = await context.Documents.SingleAsync(d => d.Title == "Signed contract");
            context.Documents.Remove(doomed);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            // What makes the deleted count possible at all: the delete is an update, so the row is still there to
            // be counted once the filter is stepped outside.
            Assert.Equal(4, await context.Documents.IgnoreQueryFilters().CountAsync());
            Assert.Equal(3, await context.Documents.CountAsync());
        }
    }

    /// <summary>
    /// Four documents: three against the partner, one against the campaign; three Contracts and one Report;
    /// two PDFs, one PNG and one CSV; sizes 1000/2000/3000/4000.
    /// </summary>
    private async Task SeedAsync()
    {
        await using var context = CreateContext();

        context.Documents.AddRange(
            Document.Create(
                "Signed contract", _contract, "k1", "contract.pdf", "application/pdf", 1000, _uploader,
                partnerId: _partner),
            Document.Create(
                "Amended contract", _contract, "k2", "amended.pdf", "application/pdf", 2000, _uploader,
                partnerId: _partner),
            Document.Create(
                "Site photo", _contract, "k3", "site.png", "image/png", 3000, _uploader,
                partnerId: _partner),
            Document.Create(
                "Donor export", _report, "k4", "donors.csv", "text/csv", 4000, _uploader,
                campaignId: _campaign));

        await context.SaveChangesAsync();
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
