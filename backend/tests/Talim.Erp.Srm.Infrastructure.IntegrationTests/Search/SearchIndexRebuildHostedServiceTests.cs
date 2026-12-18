using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Search;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests.Search;

/// <summary>
/// The hosted service's schedule (initial delay, then a second run a fixed time after startup, both on the injected
/// <see cref="TimeProvider"/>), its single-replica session lock, and its refusal to crash the host.
/// The rebuilder is a recording double; the lock is real, taken on the scope's <see cref="SrmDbContext"/> connection.
/// </summary>
public sealed class SearchIndexRebuildHostedServiceTests(SearchCaptureFixture world) : IClassFixture<SearchCaptureFixture>
{
    private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);

    private static readonly SearchOptions Schedule = new()
    {
        RebuildInitialDelay = TimeSpan.FromSeconds(30),
        RebuildDelayAfterStartup = TimeSpan.FromMinutes(10),
    };

    private SearchIndexRebuildHostedService CreateService(
        RecordingRebuilder rebuilder, TimeProvider timeProvider, SearchOptions? options = null)
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => new SrmDbContext(
            new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(world.ConnectionString).Options));
        services.AddScoped<ISearchIndexRebuilder>(_ => rebuilder);
        var provider = services.BuildServiceProvider();

        return new SearchIndexRebuildHostedService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(options ?? Schedule),
            timeProvider,
            NullLogger<SearchIndexRebuildHostedService>.Instance);
    }

    private async Task<bool> TryTakeRebuildLockElsewhereAsync(NpgsqlConnection connection)
    {
        await using var command = new NpgsqlCommand("SELECT pg_try_advisory_lock(@key)", connection);
        command.Parameters.AddWithValue("key", SearchIndexRebuildHostedService.RebuildLockKey);
        return (bool)(await command.ExecuteScalarAsync())!;
    }

    private async Task ReleaseRebuildLockElsewhereAsync(NpgsqlConnection connection)
    {
        await using var command = new NpgsqlCommand("SELECT pg_advisory_unlock(@key)", connection);
        command.Parameters.AddWithValue("key", SearchIndexRebuildHostedService.RebuildLockKey);
        await command.ExecuteScalarAsync();
    }

    [Fact]
    public async Task Runs_after_the_initial_delay_and_again_after_the_startup_delay()
    {
        var time = new ManualTimeProvider();
        var rebuilder = new RecordingRebuilder();
        using var service = CreateService(rebuilder, time);

        await service.StartAsync(CancellationToken.None);

        await time.WaitForTimerAsync();
        time.Advance(TimeSpan.FromSeconds(29));
        Assert.Equal(0, rebuilder.Runs);

        time.Advance(TimeSpan.FromSeconds(1));
        await rebuilder.WaitForRunsAsync(1);

        // The second run is measured from startup: 10 min after start, not 10 min after the first run.
        await time.WaitForTimerAsync();
        time.Advance(TimeSpan.FromMinutes(9) + TimeSpan.FromSeconds(29));
        Assert.Equal(1, rebuilder.Runs);

        time.Advance(TimeSpan.FromSeconds(1));
        await rebuilder.WaitForRunsAsync(2);

        await service.ExecuteTask!.WaitAsync(Generous);
        Assert.Equal(2, rebuilder.Runs);
        await service.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task A_failing_run_is_logged_and_does_not_stop_the_second_run_or_crash_the_host()
    {
        var time = new ManualTimeProvider();
        var rebuilder = new RecordingRebuilder { FailFirstRun = true };
        using var service = CreateService(rebuilder, time);

        await service.StartAsync(CancellationToken.None);
        await time.WaitForTimerAsync();
        time.Advance(Schedule.RebuildInitialDelay);
        await rebuilder.WaitForRunsAsync(1);

        await time.WaitForTimerAsync();
        time.Advance(Schedule.RebuildDelayAfterStartup);
        await rebuilder.WaitForRunsAsync(2);

        await service.ExecuteTask!.WaitAsync(Generous);
        Assert.True(service.ExecuteTask.IsCompletedSuccessfully);
        await service.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Stopping_during_the_initial_delay_ends_quietly_without_running()
    {
        var time = new ManualTimeProvider();
        var rebuilder = new RecordingRebuilder();
        using var service = CreateService(rebuilder, time);

        await service.StartAsync(CancellationToken.None);
        await service.StopAsync(CancellationToken.None);

        // .NET 10 starts ExecuteAsync on a background task: stopped before it begins, the task is cancelled; stopped
        // inside the delay, it completes. Either way it must not fault (which would stop the host).
        Assert.True(service.ExecuteTask!.IsCompleted);
        Assert.False(service.ExecuteTask.IsFaulted);
        Assert.Equal(0, rebuilder.Runs);
    }

    [Fact]
    public async Task Run_holds_the_session_lock_while_rebuilding_and_releases_it_after()
    {
        await using var other = new NpgsqlConnection(world.ConnectionString);
        await other.OpenAsync();
        bool? lockFreeDuringRun = null;
        var rebuilder = new RecordingRebuilder
        {
            OnRun = async () => lockFreeDuringRun = await TryTakeRebuildLockElsewhereAsync(other),
        };
        using var service = CreateService(rebuilder, TimeProvider.System);

        var ran = await service.RunOnceAsync(CancellationToken.None);

        Assert.True(ran);
        Assert.False(lockFreeDuringRun);
        Assert.True(await TryTakeRebuildLockElsewhereAsync(other));
        await ReleaseRebuildLockElsewhereAsync(other);
    }

    [Fact]
    public async Task Run_is_skipped_while_another_replica_holds_the_lock()
    {
        await using var other = new NpgsqlConnection(world.ConnectionString);
        await other.OpenAsync();
        Assert.True(await TryTakeRebuildLockElsewhereAsync(other));
        var rebuilder = new RecordingRebuilder();
        using var service = CreateService(rebuilder, TimeProvider.System);

        Assert.False(await service.RunOnceAsync(CancellationToken.None));
        Assert.Equal(0, rebuilder.Runs);

        await ReleaseRebuildLockElsewhereAsync(other);
        Assert.True(await service.RunOnceAsync(CancellationToken.None));
        Assert.Equal(1, rebuilder.Runs);
    }

    // ── Doubles ──────────────────────────────────────────────────────────────────

    private sealed class RecordingRebuilder : ISearchIndexRebuilder
    {
        private int _runs;
        private readonly SemaphoreSlim _ran = new(0);

        public bool FailFirstRun { get; init; }

        public Func<Task>? OnRun { get; init; }

        public int Runs => Volatile.Read(ref _runs);

        public async Task<SearchRebuildReport> RebuildAsync(CancellationToken ct)
        {
            try
            {
                var run = Interlocked.Increment(ref _runs);
                if (OnRun is not null)
                {
                    await OnRun();
                }

                if (FailFirstRun && run == 1)
                {
                    throw new InvalidOperationException("rebuild failed");
                }

                return new SearchRebuildReport(0, 0, TimeSpan.Zero);
            }
            finally
            {
                _ran.Release();
            }
        }

        public async Task WaitForRunsAsync(int runs)
        {
            while (Runs < runs)
            {
                Assert.True(await _ran.WaitAsync(Generous), $"Timed out waiting for run {runs}.");
            }
        }
    }

    /// <summary>A clock that only moves when told to; timers (and so <c>Task.Delay</c>) fire on
    /// <see cref="Advance"/>. Local to this file by convention (no TimeProvider.Testing package).</summary>
    private sealed class ManualTimeProvider : TimeProvider
    {
        private readonly Lock _gate = new();
        private readonly List<ManualTimer> _timers = [];
        private DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow()
        {
            lock (_gate)
            {
                return _now;
            }
        }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => GetUtcNow().UtcTicks;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(this, callback, state);
            timer.Change(dueTime, period);
            return timer;
        }

        public void Advance(TimeSpan by)
        {
            List<ManualTimer> due;
            lock (_gate)
            {
                _now += by;
                due = _timers.Where(t => t.DueAt <= _now).ToList();
                foreach (var timer in due)
                {
                    _timers.Remove(timer);
                }
            }

            foreach (var timer in due)
            {
                timer.Fire();
            }
        }

        /// <summary>Waits until the code under test has armed a timer (it does so asynchronously after a run).</summary>
        public async Task WaitForTimerAsync()
        {
            using var timeout = new CancellationTokenSource(Generous);
            while (true)
            {
                lock (_gate)
                {
                    if (_timers.Count > 0)
                    {
                        return;
                    }
                }

                // Throws (failing the test) if no timer is armed in time.
                await Task.Delay(10, timeout.Token);
            }
        }

        private void Arm(ManualTimer timer, TimeSpan dueTime)
        {
            lock (_gate)
            {
                _timers.Remove(timer);
                if (dueTime != Timeout.InfiniteTimeSpan)
                {
                    timer.DueAt = _now + dueTime;
                    _timers.Add(timer);
                }
            }
        }

        private sealed class ManualTimer(ManualTimeProvider owner, TimerCallback callback, object? state) : ITimer
        {
            public DateTimeOffset DueAt { get; set; }

            public void Fire() => callback(state);

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                owner.Arm(this, dueTime);
                return true;
            }

            public void Dispose() => owner.Arm(this, Timeout.InfiniteTimeSpan);

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }
}
