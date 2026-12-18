using FluentValidation;
using Talim.Erp.Notifications.Application.Contracts.Persistence;
using Talim.Erp.Notifications.Contracts.Messaging;
using Talim.Erp.Notifications.Infrastructure.Messaging.Consumers;
using Talim.Erp.Notifications.Infrastructure.Persistence;
using Talim.Erp.Notifications.Infrastructure.Repositories;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.SharedKernel.Events;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Messaging;
using Talim.Erp.SharedKernel.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Testcontainers.PostgreSql;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.ErrorHandling;
using Wolverine.Persistence.Durability;
using Wolverine.Postgresql;
using DomainStatus = Talim.Erp.Notifications.Domain.Enums.NotificationStatus;

namespace Talim.Erp.Modules.IntegrationTests;

/// <summary>
/// Proves the SRM → Notifications seam in the topology it runs in: a real Wolverine host with the REAL
/// <c>Talim.Erp.Notifications</c> assembly in handler discovery (not a test-local stand-in handler — a
/// stand-in is exactly why <c>HybridOutboxTopologyTests</c> never caught the consumer's service-location
/// defect), a main message store (<c>messagingdb</c>) plus the Notifications ancillary store, durable
/// local queues, and the module's own Mediator pipeline (validation + transaction behaviors) executing
/// <c>QueueNotificationCommand</c>. The assertion is ARRIVAL — a Notification row exists — not departure.
/// </summary>
public sealed class NotificationRequestedDeliveryTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _messagingDb = new PostgreSqlBuilder("postgres:16-alpine").Build();
    private readonly PostgreSqlContainer _notificationsDb = new PostgreSqlBuilder("postgres:16-alpine").Build();
    private IHost _host = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_messagingDb.StartAsync(), _notificationsDb.StartAsync());

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddLogging();

        builder.Services.AddDbContextWithWolverineIntegration<NotificationsDbContext>(o =>
            o.UseNpgsql(_notificationsDb.GetConnectionString()));
        builder.Services.AddScoped<IModuleDbContext>(sp => sp.GetRequiredService<NotificationsDbContext>());
        builder.Services.AddScoped<INotificationRepository, NotificationRepository>();

        // The queue handler ctor-depends on the email directory (Identity-implemented in production). This
        // host composes Notifications WITHOUT Identity on purpose, so a stub must stand in — without it,
        // handler activation fails and this test dies as a bare 30s poll timeout, not a clear DI error. The
        // scenario stays InApp; the stub exists so the container constructs, never to be called.
        builder.Services.AddSingleton<IUserEmailDirectory>(new NoEmails());

        // The module's Mediator pipeline, mirrored from GatewayServiceCollectionExtensions.AddMediatorServices:
        // same behaviors in the same order, because QueueNotificationCommand is ITransactional and repositories
        // only stage writes — without TransactionBehavior nothing is ever flushed and the test would fail for
        // the wrong reason.
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddValidatorsFromAssembly(typeof(NotificationsDbContext).Assembly);
        builder.Services.AddScoped<IDomainEventDispatcher, MediatorDomainEventDispatcher>();
        builder.Services.AddScoped<IPostCommitActions, PostCommitActions>();
        builder.Services.AddScoped(typeof(global::Mediator.IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        builder.Services.AddScoped(typeof(global::Mediator.IPipelineBehavior<,>), typeof(DomainExceptionBehavior<,>));
        builder.Services.AddScoped(typeof(global::Mediator.IPipelineBehavior<,>), typeof(PerformanceBehavior<,>));
        builder.Services.AddScoped(typeof(global::Mediator.IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        builder.Services.AddScoped(typeof(global::Mediator.IPipelineBehavior<,>), typeof(TransactionBehavior<,>));
        builder.Services.AddMediator();

        // MIRROR of the gateway's UseWolverine block (GatewayModuleRegistrationExtensions.RegisterGatewayModules),
        // reduced to the stores this host owns. The two blocks must change together — a divergence here means
        // this test exercises a configuration production does not run.
        builder.UseWolverine(opts =>
        {
            opts.Discovery.IncludeAssembly(typeof(NotificationRequestedIntegrationEventConsumer).Assembly);

            // Mirrors the gateway's allowlist: without it this test reproduces the defect it guards
            // against (consumer executor never built, no row — verified red before the fix landed).
            opts.CodeGeneration.AlwaysUseServiceLocationFor<global::Mediator.IMediator>();

            opts.UseEntityFrameworkCoreTransactions();

            opts.PersistMessagesWithPostgresql(_messagingDb.GetConnectionString(), "wolverine");
            opts.PersistMessagesWithPostgresql(_notificationsDb.GetConnectionString(), "wolverine", MessageStoreRole.Ancillary)
                .Enroll<NotificationsDbContext>();

            opts.Policies.UseDurableLocalQueues();
            opts.Policies.UseDurableInboxOnAllListeners();
            opts.Policies.UseDurableOutboxOnAllSendingEndpoints();

            opts.OnException<TransientMessagingException>().RetryWithCooldown(
                TimeSpan.FromMilliseconds(500),
                TimeSpan.FromSeconds(5),
                TimeSpan.FromSeconds(30))
                .Then.MoveToErrorQueue();
        });

        _host = builder.Build();

        // Provision exactly the way production does: EF migrations create the business tables, then
        // Wolverine's Admin.MigrateAsync provisions the envelope tables in every store.
        await using (var scope = _host.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<NotificationsDbContext>().Database.MigrateAsync();
        }

        await _host.StartAsync();

        foreach (var store in _host.Services.GetServices<IMessageStore>())
        {
            await store.Admin.MigrateAsync();
        }
    }

    public async Task DisposeAsync()
    {
        if (_host is not null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }

        await Task.WhenAll(_messagingDb.DisposeAsync().AsTask(), _notificationsDb.DisposeAsync().AsTask());
    }

    [Fact]
    public async Task PublishedNotificationRequest_IsConsumedByTheRealConsumer_AndCreatesAPendingNotificationRow()
    {
        var recipientUserId = Guid.NewGuid().ToString();
        var correlationId = Guid.NewGuid().ToString("N");
        var message = new NotificationRequestedIntegrationEvent(
            EventId: Guid.NewGuid(),
            SourceModule: "Srm",
            RecipientUserId: recipientUserId,
            RecipientEmail: null,
            RecipientPhoneNumber: null,
            Channel: NotificationChannel.InApp,
            Subject: "A task was assigned to you",
            Body: "You have been assigned the task \"Review partner\".",
            TemplateKey: null,
            ScheduledSendUtc: null,
            CorrelationId: correlationId,
            Metadata: new Dictionary<string, string> { ["EntityType"] = "Task", ["ActionUrl"] = "/tasks/42" });

        await using (var scope = _host.Services.CreateAsyncScope())
        {
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
            await bus.PublishAsync(message);
        }

        var row = await WaitForNotificationAsync(correlationId, TimeSpan.FromSeconds(30));

        Assert.NotNull(row);
        Assert.Equal(DomainStatus.Pending, row.Status);
        Assert.Equal(recipientUserId, row.Recipient.UserId);
        Assert.Equal("A task was assigned to you", row.Subject);
    }

    private sealed class NoEmails : IUserEmailDirectory
    {
        public Task<string?> GetEmailAsync(Guid localUserId, CancellationToken cancellationToken = default)
            => Task.FromResult<string?>(null);
    }

    private async Task<Talim.Erp.Notifications.Domain.Aggregates.Notification?> WaitForNotificationAsync(
        string correlationId, TimeSpan timeout)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            await using var scope = _host.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
            var row = await db.Notifications.AsNoTracking()
                .FirstOrDefaultAsync(n => n.CorrelationId == correlationId);
            if (row is not null)
            {
                return row;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }

        return null;
    }
}
