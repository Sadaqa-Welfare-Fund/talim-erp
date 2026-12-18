using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Infrastructure.Search;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests.Search;

/// <summary>
/// The rebuild fills <c>SearchDocuments</c> from source with the same runtime projection SQL the capture path runs,
/// and sweeps rows whose source is gone or soft-deleted. Tests in this class share one database and run one at a
/// time; each asserts on its own ids, except the parity test, which compares the whole table.
/// </summary>
public sealed class SearchIndexRebuildTests(SearchCaptureFixture world) : IClassFixture<SearchCaptureFixture>
{
    private static readonly DateTimeOffset T0 = SearchTestHarness.T0;
    private static readonly DateTimeOffset T1 = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset T2 = new(2026, 3, 3, 9, 0, 0, TimeSpan.Zero);

    private readonly SearchTestHarness _harness = new(world);

    private async Task<SearchRebuildReport> RebuildAsync(int batchSize = 500)
    {
        await using var context = _harness.CreatePlainContext();
        var rebuilder = new SearchIndexRebuilder(
            context, Options.Create(new SearchOptions { RebuildBatchSize = batchSize }), TimeProvider.System);
        return await rebuilder.RebuildAsync(CancellationToken.None);
    }

    private static Guid[] Sorted(params Guid[] ids) => ids.Order().ToArray();

    /// <summary>A row that claims to index a record that never existed.</summary>
    private async Task<Guid> AddPhantomRowAsync(string entityType)
    {
        var id = Guid.NewGuid();
        await using var context = _harness.CreatePlainContext();
        context.SearchDocuments.Add(new SearchDocument
        {
            EntityType = entityType,
            EntityId = id,
            Title = $"Phantom-{id:N}",
            CreatedOnUtc = T0,
            UpdatedOnUtc = T0,
        });
        await context.SaveChangesAsync();
        return id;
    }

    private async Task<List<string>> SnapshotAsync()
    {
        await using var context = _harness.CreatePlainContext();
        var rows = await context.SearchDocuments.AsNoTracking()
            .OrderBy(d => d.EntityType).ThenBy(d => d.EntityId)
            .ToListAsync();
        return rows.Select(r => JsonSerializer.Serialize(r)).ToList();
    }

    [Fact]
    public async Task Rebuild_fills_one_row_per_live_record_and_none_for_soft_deleted()
    {
        var r = await _harness.CreateAllWithoutCaptureAsync();
        var deleted = Note.Create("Soon gone.", Guid.NewGuid(), partnerId: r.Partner);
        await _harness.SeedWithoutCaptureAsync(context =>
        {
            context.Set<Note>().Add(deleted);
            return Task.CompletedTask;
        }, T0);
        await _harness.SeedWithoutCaptureAsync(async context =>
            context.Remove(await context.Set<Note>().SingleAsync(n => n.Id == deleted.Id)), T1);

        Assert.Null(await _harness.RowAsync("Partners", r.Partner));

        var report = await RebuildAsync();

        foreach (var (type, id) in new[]
                 {
                     ("Partners", r.Partner), ("Contacts", r.Contact), ("Campaigns", r.Campaign),
                     ("Projects", r.Project), ("Tasks", r.Task), ("Notes", r.Note), ("Documents", r.Document),
                 })
        {
            Assert.NotNull(await _harness.RowAsync(type, id));
        }

        Assert.Null(await _harness.RowAsync("Notes", deleted.Id));

        var partner = await _harness.RequiredRowAsync("Partners", r.Partner);
        Assert.StartsWith("Acme-", partner.Title);
        Assert.Equal(Sorted(world.CountryId, world.OtherCountryId), partner.CountryIds);
        Assert.Equal(Sorted(world.Red, world.Blue), partner.TagIds);
        Assert.True(report.Upserted >= 7, $"Expected at least 7 upserted rows, got {report.Upserted}.");
        Assert.True(report.Elapsed >= TimeSpan.Zero);

        // Idempotent: a second run finds every row already current and writes nothing.
        var again = await RebuildAsync();
        Assert.Equal(0, again.Upserted);
        Assert.Equal(0, again.Deleted);
    }

    [Fact]
    public async Task Rebuild_deletes_orphans()
    {
        var r = await _harness.CreateAllAsync();
        var campaign = Campaign.Create(
            $"Gone-{Guid.NewGuid():N}", T0, world.CampaignTypeId, CampaignPeriod.Create(T0, T0.AddMonths(1)));
        await _harness.RunAsync(context =>
        {
            context.Campaigns.Add(campaign);
            return Task.CompletedTask;
        }, T0);
        Assert.NotNull(await _harness.RowAsync("Campaigns", campaign.Id));

        // Behind the index's back: a hard delete, a soft delete, and a row for a record that never existed.
        await using (var context = _harness.CreatePlainContext())
        {
            await context.Database.ExecuteSqlAsync($"""DELETE FROM "Campaigns" WHERE "Id" = {campaign.Id}""");
            await context.Database.ExecuteSqlAsync($"""UPDATE "Notes" SET "IsDeleted" = true WHERE "Id" = {r.Note}""");
        }

        var phantom = await AddPhantomRowAsync("Tasks");

        var report = await RebuildAsync();

        Assert.Null(await _harness.RowAsync("Campaigns", campaign.Id));
        Assert.Null(await _harness.RowAsync("Notes", r.Note));
        Assert.Null(await _harness.RowAsync("Tasks", phantom));
        Assert.NotNull(await _harness.RowAsync("Partners", r.Partner));
        Assert.NotNull(await _harness.RowAsync("Tasks", r.Task));
        Assert.True(report.Deleted >= 3, $"Expected at least 3 deleted rows, got {report.Deleted}.");
    }

    [Fact]
    public async Task Parity_after_commands_equals_truncate_and_rebuild()
    {
        // Earlier tests in this class seed behind the index's back; start from a table equal to the projection.
        await RebuildAsync();

        var r = await _harness.CreateAllAsync();
        var gone = Campaign.Create(
            $"Gone-{Guid.NewGuid():N}", T0, world.CampaignTypeId, CampaignPeriod.Create(T0, T0.AddMonths(1)));
        await _harness.RunAsync(context =>
        {
            context.Campaigns.Add(gone);
            return Task.CompletedTask;
        }, T0);

        await _harness.RunAsync(async context =>
        {
            (await context.Partners.SingleAsync(p => p.Id == r.Partner)).Rename("Água Potável Partner");

            var contact = await context.Contacts.Include(c => c.Tags).SingleAsync(c => c.Id == r.Contact);
            contact.SetTags([world.Red, world.Blue]);
            await new ContactRepository(context).UpdateAsync(contact);

            (await context.Projects.SingleAsync(p => p.Id == r.Project)).Submit(T1);
            (await context.Set<TaskItem>().SingleAsync(t => t.Id == r.Task)).Start(T1);

            context.Remove(await context.Set<Note>().SingleAsync(n => n.Id == r.Note));
            context.Set<Note>().Add(Note.Create("A second thought.", Guid.NewGuid(), campaignId: r.Campaign));

            context.Campaigns.Remove(await context.Campaigns.SingleAsync(c => c.Id == gone.Id));
        }, T1);

        await _harness.RunAsync(context =>
        {
            context.PartnerAssessmentRatings.Add(PartnerAssessmentRating.Create(
                r.Partner, world.CriterionId, "Communication", 3, null, Guid.NewGuid(), T2));
            return Task.CompletedTask;
        }, T2);

        var captured = await SnapshotAsync();
        Assert.NotEmpty(captured);

        await using (var context = _harness.CreatePlainContext())
        {
            await context.Database.ExecuteSqlRawAsync("""TRUNCATE "SearchDocuments" """);
        }

        var report = await RebuildAsync();
        var rebuilt = await SnapshotAsync();

        Assert.Equal(captured, rebuilt);
        Assert.Equal(captured.Count, report.Upserted);
        Assert.Equal(0, report.Deleted);
    }

    [Fact]
    public async Task Batches_smaller_than_total_still_cover_everything()
    {
        var partners = Enumerable.Range(0, 5).Select(_ => _harness.NewPartner()).ToList();
        var notes = partners.Take(3)
            .Select(p => Note.Create($"About {p.Name}", Guid.NewGuid(), partnerId: p.Id))
            .ToList();
        await _harness.SeedWithoutCaptureAsync(context =>
        {
            context.Partners.AddRange(partners);
            context.Set<Note>().AddRange(notes);
            return Task.CompletedTask;
        }, T0);
        var phantoms = new List<Guid>();
        for (var i = 0; i < 5; i++)
        {
            phantoms.Add(await AddPhantomRowAsync("Partners"));
        }

        await RebuildAsync(batchSize: 2);

        foreach (var partner in partners)
        {
            Assert.NotNull(await _harness.RowAsync("Partners", partner.Id));
        }

        foreach (var note in notes)
        {
            Assert.NotNull(await _harness.RowAsync("Notes", note.Id));
        }

        foreach (var phantom in phantoms)
        {
            Assert.Null(await _harness.RowAsync("Partners", phantom));
        }
    }
}
