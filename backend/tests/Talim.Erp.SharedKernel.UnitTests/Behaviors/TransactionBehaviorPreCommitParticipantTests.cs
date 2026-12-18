using Ardalis.Result;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.SharedKernel.Events;
using Talim.Erp.SharedKernel.Messaging;
using Talim.Erp.SharedKernel.Persistence;
using Mediator;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using System.Data.Common;

namespace Talim.Erp.SharedKernel.UnitTests.Behaviors;

/// <summary>
/// <see cref="IPreCommitParticipant"/> runs inside the command's transaction after the last drain-loop save
/// and before commit; a throw rolls back, and a participant that stages tracked changes trips a guard.
/// </summary>
public sealed class TransactionBehaviorPreCommitParticipantTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly List<string> _log = [];
    private readonly TestModuleDbContext _db;

    public TransactionBehaviorPreCommitParticipantTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        using (var setup = new TestModuleDbContext(Options(null)))
        {
            setup.Database.EnsureCreated();
        }

        _db = new TestModuleDbContext(Options(new CommitRecorder(_log)));
        _db.SavedChanges += (_, _) => _log.Add("save");
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task Participant_runs_after_the_last_drain_save_and_before_commit()
    {
        var participant = new RecordingParticipant(_log);
        var behavior = CreateBehavior(participant);

        await behavior.Handle(new FakeCommand(), StageARow("row"), CancellationToken.None);

        Assert.Equal(["save", "participant", "commit"], _log);
    }

    [Fact]
    public async Task Participant_runs_after_a_second_generation_drain_save()
    {
        var participant = new RecordingParticipant(_log);
        var dispatcher = new Mock<IDomainEventDispatcher>();
        dispatcher
            .Setup(d => d.DispatchAsync(It.IsAny<IEnumerable<IDomainEvent>>(), It.IsAny<CancellationToken>()))
            .Callback(() => _db.Items.Add(new TestEntity { Name = "second-generation" }))
            .Returns(Task.CompletedTask);
        var behavior = new TransactionBehavior<FakeCommand, Result>([_db], dispatcher.Object, [], [participant],
            new PostCommitActions(), NullLogger<TransactionBehavior<FakeCommand, Result>>.Instance);

        await behavior.Handle(
            new FakeCommand(),
            (_, _) =>
            {
                var raiser = new EventRaiser();
                raiser.Raise(Mock.Of<IDomainEvent>());
                _db.Raisers.Add(raiser);
                return ValueTask.FromResult(Result.Success());
            },
            CancellationToken.None);

        Assert.Equal(["save", "save", "participant", "commit"], _log);
    }

    [Fact]
    public async Task Throwing_participant_rolls_back()
    {
        var participant = new RecordingParticipant(_log) { Throw = new InvalidOperationException("boom") };
        var behavior = CreateBehavior(participant);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            behavior.Handle(new FakeCommand(), StageARow("rolled-back"), CancellationToken.None).AsTask());

        Assert.Equal("boom", ex.Message);
        Assert.DoesNotContain("commit", _log);
        Assert.Empty(_db.ChangeTracker.Entries());
        await using var fresh = new TestModuleDbContext(Options(null));
        Assert.False(await fresh.Items.AnyAsync(), "row survived the rollback");
    }

    [Fact]
    public async Task Participant_is_not_called_when_nothing_is_dirty()
    {
        var participant = new RecordingParticipant(_log);
        var behavior = CreateBehavior(participant);

        await behavior.Handle(new FakeCommand(), (_, _) => ValueTask.FromResult(Result.Success()), CancellationToken.None);

        Assert.Equal(0, participant.Calls);
    }

    [Fact]
    public async Task Participant_is_not_called_for_failure_result()
    {
        var participant = new RecordingParticipant(_log);
        var behavior = CreateBehavior(participant);

        await behavior.Handle(
            new FakeCommand(),
            (_, _) =>
            {
                _db.Items.Add(new TestEntity { Name = "discarded" });
                return ValueTask.FromResult(Result.Conflict());
            },
            CancellationToken.None);

        Assert.Equal(0, participant.Calls);
    }

    [Fact]
    public async Task Participant_that_stages_an_entity_triggers_the_guard()
    {
        var participant = new RecordingParticipant(_log)
        {
            OnRun = ctx => ctx.Add(new TestEntity { Name = "sneaky" }),
        };
        var behavior = CreateBehavior(participant);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            behavior.Handle(new FakeCommand(), StageARow("row"), CancellationToken.None).AsTask());

        Assert.Contains(nameof(FakeCommand), ex.Message);
        Assert.Contains("pre-commit participant", ex.Message);
        Assert.DoesNotContain("commit", _log);
        Assert.Empty(_db.ChangeTracker.Entries());
        await using var fresh = new TestModuleDbContext(Options(null));
        Assert.False(await fresh.Items.AnyAsync(), "row survived the rollback");
    }

    private TransactionBehavior<FakeCommand, Result> CreateBehavior(IPreCommitParticipant participant) =>
        new([_db], Mock.Of<IDomainEventDispatcher>(), [], [participant], new PostCommitActions(),
            NullLogger<TransactionBehavior<FakeCommand, Result>>.Instance);

    private MessageHandlerDelegate<FakeCommand, Result> StageARow(string name) =>
        (_, _) =>
        {
            _db.Items.Add(new TestEntity { Name = name });
            return ValueTask.FromResult(Result.Success());
        };

    private DbContextOptions<TestModuleDbContext> Options(IInterceptor? interceptor)
    {
        var builder = new DbContextOptionsBuilder<TestModuleDbContext>().UseSqlite(_connection);
        if (interceptor is not null)
        {
            builder.AddInterceptors(interceptor);
        }

        return builder.Options;
    }

    private sealed class RecordingParticipant(List<string> log) : IPreCommitParticipant
    {
        public int Calls { get; private set; }
        public Exception? Throw { get; init; }
        public Action<DbContext>? OnRun { get; init; }

        public ValueTask BeforeCommitAsync(DbContext context, CancellationToken cancellationToken)
        {
            Calls++;
            log.Add("participant");
            OnRun?.Invoke(context);
            return Throw is null ? ValueTask.CompletedTask : ValueTask.FromException(Throw);
        }
    }

    private sealed class CommitRecorder(List<string> log) : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction, TransactionEventData eventData, InterceptionResult result,
            CancellationToken cancellationToken = default)
        {
            log.Add("commit");
            return ValueTask.FromResult(result);
        }
    }

    private sealed record FakeCommand : IMessage, ITransactional;

    private sealed class TestEntity
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    private sealed class EventRaiser : IHasDomainEvents
    {
        private readonly List<IDomainEvent> _events = [];
        public int Id { get; set; }

        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public IReadOnlyCollection<IDomainEvent> DomainEvents => _events;

        public void Raise(IDomainEvent e) => _events.Add(e);
        public void ClearDomainEvents() => _events.Clear();

        public IEnumerable<IDomainEvent> TakeDomainEvents()
        {
            var taken = _events.ToList();
            _events.Clear();
            return taken;
        }
    }

    private sealed class TestModuleDbContext(DbContextOptions<TestModuleDbContext> options)
        : DbContext(options), IModuleDbContext
    {
        public DbSet<TestEntity> Items => Set<TestEntity>();
        public DbSet<EventRaiser> Raisers => Set<EventRaiser>();
        public DbContext Instance => this;
    }
}
