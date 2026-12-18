using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Interceptors;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The note statistics against real Postgres. Two things are under test that no other module could exercise: a
/// five-way derived owner partition, and the first soft-deletable aggregate — where the count of retracted rows
/// has to come from outside the query filter while leaving every other number describing what a read can see.
/// <para>
/// Like <see cref="NoteSoftDeleteTests"/> and unlike the other suites here, these contexts attach the SharedKernel
/// interceptors explicitly. They are wired at the composition root in production, and a context built straight
/// from <c>DbContextOptionsBuilder</c> has none — which for an audited aggregate only means unstamped columns,
/// but here would make <c>Remove()</c> issue a real DELETE and every retraction assertion prove the opposite of
/// what it claims.
/// </para>
/// </summary>
public sealed class NoteStatisticsPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Created = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _partner;
    private Guid _campaign;
    private Guid _author;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var country = Country.Create("Freedonia", TestCatalogueCode.Next());
        var countryCity = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var partnerType = PartnerType.Create("NGO");
        var campaignType = CampaignType.Create("Fundraising", TestCatalogueCode.Next());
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

        _partner = partner.Id;
        _campaign = campaign.Id;
        _author = Guid.NewGuid();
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
    public async Task An_empty_module_reports_zeros_rather_than_failing()
    {
        await using var context = CreateContext();
        var counts = await new NoteRepository(context).GetStatisticsAsync(CancellationToken.None);

        Assert.Equal(0, counts.Total);
        Assert.Equal(0, counts.Retracted);
        Assert.Empty(counts.ByOwnerKind);
    }

    [Fact]
    public async Task Owner_kind_groups_in_sql_across_five_columns()
    {
        await SeedAsync();

        await using var context = CreateContext();

        // The axis has no column behind it, so the grouping is a five-way CASE the provider has to translate. A
        // fallback to client evaluation would read the table to produce five numbers and would look identical
        // from the outside — hence asserting the SQL, not only the counts.
        var partner = NoteOwnerKind.Partner.Name;
        var campaign = NoteOwnerKind.Campaign.Name;
        var project = NoteOwnerKind.Project.Name;
        var contact = NoteOwnerKind.Contact.Name;
        var task = NoteOwnerKind.Task.Name;

        var grouped = context.Notes
            .GroupBy(n =>
                n.PartnerId != null ? partner
                : n.CampaignId != null ? campaign
                : n.ProjectId != null ? project
                : n.ContactId != null ? contact
                : task)
            .Select(g => new { Kind = g.Key, Count = g.Count() });

        var sql = grouped.ToQueryString();
        Assert.Contains("GROUP BY", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CASE", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task The_partition_sums_to_the_total()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new NoteRepository(context).GetStatisticsAsync(CancellationToken.None);

        Assert.Equal(4, counts.Total);
        Assert.Equal(counts.Total, counts.ByOwnerKind.Values.Sum());
        Assert.Equal(3, counts.ByOwnerKind[NoteOwnerKind.Partner]);
        Assert.Equal(1, counts.ByOwnerKind[NoteOwnerKind.Campaign]);
        Assert.False(counts.ByOwnerKind.ContainsKey(NoteOwnerKind.Project));
    }

    [Fact]
    public async Task A_retracted_note_leaves_the_total_and_its_bucket_and_enters_the_scalar()
    {
        await SeedAsync();

        await using (var context = CreateContext())
        {
            var note = await context.Notes.FirstAsync(n => n.PartnerId == _partner);
            context.Notes.Remove(note);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var counts = await new NoteRepository(context).GetStatisticsAsync(CancellationToken.None);

            // The row survives, invisible: total drops, the partner bucket drops with it, and the retracted
            // scalar is the only place the note is still counted.
            Assert.Equal(3, counts.Total);
            Assert.Equal(2, counts.ByOwnerKind[NoteOwnerKind.Partner]);
            Assert.Equal(1, counts.Retracted);
        }
    }

    [Fact]
    public async Task The_partition_still_sums_to_the_total_after_retractions()
    {
        await SeedAsync();

        await using (var context = CreateContext())
        {
            var notes = await context.Notes.Where(n => n.PartnerId == _partner).Take(2).ToListAsync();
            context.Notes.RemoveRange(notes);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var counts = await new NoteRepository(context).GetStatisticsAsync(CancellationToken.None);

            // The invariant the hidden-row rule exists to protect: retractions move rows out of the working set
            // wholesale, so the arithmetic inside the response never stops holding.
            Assert.Equal(counts.Total, counts.ByOwnerKind.Values.Sum());
            Assert.Equal(2, counts.Total);
            Assert.Equal(2, counts.Retracted);
        }
    }

    [Fact]
    public async Task The_row_survives_retraction()
    {
        await SeedAsync();

        await using (var context = CreateContext())
        {
            var note = await context.Notes.FirstAsync(n => n.CampaignId == _campaign);
            context.Notes.Remove(note);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            // What makes the retracted count possible at all: the delete is an update, so the row is still there
            // to be counted once the filter is stepped outside.
            var all = await context.Notes.IgnoreQueryFilters().CountAsync();
            var visible = await context.Notes.CountAsync();

            Assert.Equal(4, all);
            Assert.Equal(3, visible);
        }
    }

    /// <summary>
    /// Four notes: three against the partner, one against the campaign. Nothing against a project, contact or
    /// task, so the handler's seeding of empty members is observable as the query's omission.
    /// </summary>
    private async Task SeedAsync()
    {
        await using var context = CreateContext();

        context.Notes.AddRange(
            Note.Create("Met the finance lead", _author, partnerId: _partner),
            Note.Create("Signed MoU received", _author, partnerId: _partner),
            Note.Create("Site visit booked", _author, partnerId: _partner),
            Note.Create("Appeal launch moved", _author, campaignId: _campaign));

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
