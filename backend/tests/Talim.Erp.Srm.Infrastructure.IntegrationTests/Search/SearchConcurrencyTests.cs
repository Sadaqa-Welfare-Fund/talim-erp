using Microsoft.EntityFrameworkCore;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Search;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests.Search;

/// <summary>
/// "Last committer re-projects": two units of work on the same record, one activating the partner and the other
/// editing only its tags, each projecting inside its own transaction. The status edit touches no key column, so its
/// row lock (FOR NO KEY UPDATE) does not conflict with the FK check (FOR KEY SHARE) of the tag insert: the two
/// units never wait on a source row, only on the key's advisory lock. (A rename would: <c>Name</c> is unique.)
/// The second to project must wait on the key's advisory lock until the first commits, so its fresh statement
/// snapshot sees the other's write and the final row reflects both — whichever runs first.
/// </summary>
public sealed class SearchConcurrencyTests(SearchCaptureFixture world) : IClassFixture<SearchCaptureFixture>
{
    private static readonly TimeSpan BlockedWindow = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);

    private readonly SearchTestHarness _harness = new(world);

    public enum First
    {
        Status,
        Tags,
    }

    [Theory]
    [InlineData(First.Status)]
    [InlineData(First.Tags)]
    public async Task Two_transactions_on_same_key_commit_in_either_order_final_row_reflects_both(First first)
    {
        var partner = _harness.NewPartner();
        partner.SetTags([world.Red]);
        await _harness.RunAsync(context =>
        {
            context.Partners.Add(partner);
            return Task.CompletedTask;
        }, SearchTestHarness.T0);
        SearchKey[] keys = [new(SrmModule.Partners, partner.Id)];

        await using var status = _harness.CreatePlainContext();
        await using var tags = _harness.CreatePlainContext();

        async Task StageStatusAsync()
        {
            (await status.Partners.SingleAsync(p => p.Id == partner.Id)).Activate(SearchTestHarness.T0);
            await status.SaveChangesAsync();
        }

        async Task StageTagsAsync()
        {
            // Only the link rows change: no UPDATE of the partner row, so no row lock to wait on.
            var tracked = await tags.Partners.Include(p => p.Tags).SingleAsync(p => p.Id == partner.Id);
            tracked.SetTags([world.Blue, world.Green]);
            await tags.SaveChangesAsync();
        }

        var (firstContext, firstStage, secondContext, secondStage) = first == First.Status
            ? (status, (Func<Task>)StageStatusAsync, tags, (Func<Task>)StageTagsAsync)
            : (tags, StageTagsAsync, status, StageStatusAsync);

        await using var firstTx = await firstContext.Database.BeginTransactionAsync();
        await using var secondTx = await secondContext.Database.BeginTransactionAsync();

        await firstStage();
        await SearchProjector.ProjectAsync(firstContext.Database, keys, CancellationToken.None);

        // The second unit's own write goes through; only its projection waits for the first's commit.
        await secondStage();
        var secondProjection = SearchProjector.ProjectAsync(secondContext.Database, keys, CancellationToken.None);
        // Not the proof: without the advisory lock the second upsert would block too (ON CONFLICT waits on the
        // SearchDocuments row) — and then write EXCLUDED computed from its stale snapshot. The final-row
        // assertions below are what catch that; keep them.
        var winner = await Task.WhenAny(secondProjection, Task.Delay(BlockedWindow));
        Assert.NotSame(secondProjection, winner);

        await firstTx.CommitAsync();
        await secondProjection.WaitAsync(Generous);
        await secondTx.CommitAsync();

        // The real proof: both edits survive, whichever unit committed last.
        var row = await _harness.RequiredRowAsync("Partners", partner.Id);
        Assert.Equal("Active", row.Status);
        Assert.Equal(new[] { world.Blue, world.Green }.Order(), row.TagIds);
    }

    [Fact]
    public async Task Rebuild_running_while_a_live_write_holds_the_key_never_writes_the_stale_row()
    {
        var partner = _harness.NewPartner();
        await _harness.RunAsync(context =>
        {
            context.Partners.Add(partner);
            return Task.CompletedTask;
        }, SearchTestHarness.T0);
        Assert.Equal("Draft", (await _harness.RequiredRowAsync("Partners", partner.Id)).Status);
        SearchKey[] keys = [new(SrmModule.Partners, partner.Id)];

        // A live unit of work activates the partner and projects, holding the key until it commits.
        await using var live = _harness.CreatePlainContext();
        await using var liveTx = await live.Database.BeginTransactionAsync();
        (await live.Partners.SingleAsync(p => p.Id == partner.Id)).Activate(SearchTestHarness.T0);
        await live.SaveChangesAsync();
        await SearchProjector.ProjectAsync(live.Database, keys, CancellationToken.None);

        // Meanwhile a rebuild, one key per batch, reaches the same partner: its batch must wait for the live commit
        // and then project from a snapshot that contains it, rather than overwrite it with the old "Draft".
        await using var rebuildContext = _harness.CreatePlainContext();
        var rebuilder = new SearchIndexRebuilder(
            rebuildContext,
            Microsoft.Extensions.Options.Options.Create(new SearchOptions { RebuildBatchSize = 1 }),
            TimeProvider.System);
        var rebuild = rebuilder.RebuildAsync(CancellationToken.None);
        var winner = await Task.WhenAny(rebuild, Task.Delay(BlockedWindow));
        Assert.NotSame(rebuild, winner);

        await liveTx.CommitAsync();
        await rebuild.WaitAsync(Generous);

        // The real proof (as above, the blocked check alone would also hold without the advisory lock).
        Assert.Equal("Active", (await _harness.RequiredRowAsync("Partners", partner.Id)).Status);
    }
}
