using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Notifications.Infrastructure.Authorization;
using Talim.Erp.Notifications.Infrastructure.Options;
using Talim.Erp.SharedKernel.Persistence;
using Microsoft.EntityFrameworkCore;
using Resend;
using Wolverine.EntityFrameworkCore;

namespace Talim.Erp.Notifications.Infrastructure.Extensions;

/// <summary>
/// Provides composition helpers for wiring the notifications module into the hosting application.
/// </summary>
public static class NotificationsModuleExtensions
{
    private const string DatabaseResourceName = "notificationsdb";

    /// <summary>
    /// Registers notifications module services including persistence, messaging, and background workers.
    /// </summary>
    /// <param name="builder">The host application builder.</param>
    /// <param name="logger">Logger used to emit registration diagnostics.</param>
    /// <returns>The same builder instance for fluent chaining.</returns>
    public static IHostApplicationBuilder AddNotificationsModuleServices(
        this IHostApplicationBuilder builder,
        ILogger logger)
    {
        // Declare the permission keys this module enforces; the reconciler seeds them as IsSystem records.
        builder.Services.AddSingleton<IModulePermissionManifest, NotificationsPermissionManifest>();

        // Register the context with Wolverine's EF Core integration so this module's database hosts its
        // OWN durable outbox tables (see NotificationsDbContext.OnModelCreating + the gateway's ancillary-
        // store registration), giving a true transactional outbox. The (IServiceProvider, options) overload
        // lets us keep attaching the cross-cutting EF Core save interceptors (audit + concurrency) registered
        // via AddSharedKernelInterceptors — EF Core does NOT auto-discover IInterceptor services from DI.
        var connectionString = builder.Configuration[$"ConnectionStrings:{DatabaseResourceName}"];
        builder.Services.AddDbContextWithWolverineIntegration<NotificationsDbContext>((sp, options) => options
            .UseNpgsql(connectionString)
            .AddInterceptors(sp.GetServices<Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor>()));

        // Layer Aspire's Npgsql enrichment (OpenTelemetry tracing/metrics + health check + command timeout)
        // onto the Wolverine-integrated context. Retry is DISABLED on purpose: the transactional-outbox flow
        // uses user-initiated transactions (TransactionBehavior, the dispatcher's delivered-tx), which Npgsql's
        // retrying execution strategy forbids — and retrying a block that performs an external send would
        // duplicate it. Connection-level retry would mean wrapping each transaction in an execution strategy
        // (excluding sends); deferred. See TODOS.md.
        builder.EnrichNpgsqlDbContext<NotificationsDbContext>(settings =>
        {
            settings.DisableRetry = true;
            // The explicit DbContextHealthCheck<NotificationsDbContext> ("notifications-db") below already
            // covers connectivity (and carries the name the gateway's health filtering uses) — no duplicate.
            settings.DisableHealthChecks = true;
        });
        builder.Services.AddScoped<IModuleDbContext>(sp => sp.GetRequiredService<NotificationsDbContext>());

        builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
        builder.Services.AddScoped<INotificationTemplateRepository, NotificationTemplateRepository>();
        builder.Services.AddScoped<INotificationPreferenceRepository, NotificationPreferenceRepository>();

        // Mediator is registered ONCE by the gateway (AddMediatorServices); its source generator discovers
        // this module's handlers via the gateway's project reference. A per-module AddMediator() here would
        // create a competing dispatcher and a first-wins IMediator that breaks cross-module routing.
        builder.Services.AddValidatorsFromAssembly(typeof(AppAssemblyReference).Assembly);

        // Email provider options — standardized on AddOptions().Bind().ValidateOnStart() for uniform binding
        // with the dispatcher options and the Identity module's convention (previously plain Configure<T> with
        // no eager validation). These option classes carry no data annotations yet, so ValidateDataAnnotations
        // is intentionally omitted; ValidateOnStart still forces the binding to resolve eagerly at startup.
        builder.Services.AddOptions<ResendOptions>()
            .Bind(builder.Configuration.GetSection("Notifications:Resend"))
            .ValidateOnStart();
        builder.Services.AddOptions<SendGridOptions>()
            .Bind(builder.Configuration.GetSection("Notifications:SendGrid"))
            .ValidateOnStart();
        builder.Services.AddOptions<MailKitSmtpOptions>()
            .Bind(builder.Configuration.GetSection("Notifications:Smtp"))
            .ValidateOnStart();

        // Resend client (IResend)
        builder.Services.AddOptions<ResendClientOptions>()
            .Configure<Microsoft.Extensions.Options.IOptions<ResendOptions>>((clientOpts, resendOpts) =>
            {
                clientOpts.ApiToken = resendOpts.Value.ApiKey;
            });
        builder.Services.AddTransient<IResend, ResendClient>();

        // Email senders
        builder.Services.AddScoped<ResendEmailSender>();
        // SendGrid uses an IHttpClientFactory-managed (pooled) HttpClient rather than newing a
        // SendGridClient(apiKey) — and therefore a fresh internal HttpClient/handler — on every send (which
        // leaks sockets under load). AddHttpClient<T> registers the typed client and injects its HttpClient.
        builder.Services.AddHttpClient<SendGridEmailSender>();
        builder.Services.AddScoped<MailKitEmailSender>();
        builder.Services.AddScoped<IEmailSender, EmailSenderDispatcher>();

        builder.Services.AddScoped<INotificationContentBuilder, NotificationContentBuilder>();
        builder.Services.AddScoped<INotificationDispatcher, NotificationDispatcher>();
        builder.Services
            .AddOptions<NotificationDispatcherOptions>()
            .Bind(builder.Configuration.GetSection("Notifications:Dispatcher"))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // Portal origin for absolute links in rendered notifications ({{PortalUrl}}{{ActionUrl}}). The class
        // default is the frontend dev origin; production must configure it or CTAs point at localhost.
        builder.Services.AddOptions<PortalOptions>()
            .Bind(builder.Configuration.GetSection("Notifications:Portal"))
            .ValidateOnStart();

        // Notification channels
        builder.Services.AddScoped<INotificationChannel, EmailNotificationChannel>();
        builder.Services.AddScoped<INotificationChannel, InAppNotificationChannel>();

        builder.Services.AddQuartz(configurator =>
        {
            var jobKey = new JobKey("StalePendingNotificationsMonitorJob");
            configurator.AddJob<StalePendingNotificationsMonitorJob>(options => options.WithIdentity(jobKey));
            configurator.AddTrigger(options => options
                .ForJob(jobKey)
                .WithIdentity("StalePendingNotificationsMonitorTrigger")
                .WithCronSchedule("0 0 9 * * ?", cron => cron.InTimeZone(TimeZoneInfo.Utc)));
        });

        builder.Services.AddSingleton<NotificationDispatcherHealthState>();
        builder.Services.AddHostedService<NotificationDispatcherHostedService>();

        builder.Services.AddHealthChecks()
            .AddCheck<NotificationDispatcherHealthCheck>("notification-dispatcher")
            .AddCheck<SharedKernel.HealthChecks.DbContextHealthCheck<NotificationsDbContext>>("notifications-db");

        logger.LogInformation("Notifications module services registered");

        return builder;
    }

    /// <summary>
    /// Ensures the notifications database exists and seeds default templates if necessary.
    /// </summary>
    /// <param name="app">The web application instance.</param>
    /// <returns>The application instance to support fluent configuration.</returns>
    public static async Task<WebApplication> EnsureNotificationsModuleDatabaseAsync(this WebApplication app)
    {
        var nowUtc = app.Services.GetRequiredService<TimeProvider>().GetUtcNow();

        await MigrationRunner.RunForModuleAsync<NotificationsDbContext>(
            app.Services,
            app.Lifetime,
            loggerCategory: "NotificationsDatabase",
            seedAsync: (db, ct) => SeedNotificationTemplatesAsync(db, nowUtc, ct));

        return app;
    }

    private static async Task SeedNotificationTemplatesAsync(DbContext db, DateTimeOffset nowUtc, CancellationToken ct)
    {
        var context = (NotificationsDbContext)db;

        var seedTemplates = new (string Key, string Subject)[]
        {
            ("registration-welcome", "Welcome to Talim.Erp, {{FirstName}}!"),
            ("role-assigned", "New role assigned: {{RoleName}}"),
            ("role-revoked", "Role revoked: {{RoleName}}"),
            ("password-reset", "Password reset for Talim.Erp"),
            ("profile-updated", "Profile updated"),
            // SRM task pair. Subject is {{Headline}} on purpose: the pair builder defaults that token from
            // the event's subject, so the email subject and the in-app copy come from exactly one place —
            // the rendered subject comes from THIS template, never from the event's Subject field directly.
            ("srm.task-assigned", "{{Headline}}"),
            ("srm.task-reassigned", "{{Headline}}"),
            ("srm.campaign-assigned", "{{Headline}}"),
            ("srm.project-assigned", "{{Headline}}")
        };

        foreach (var (key, subject) in seedTemplates)
        {
            var body = EmailTemplateLoader.LoadTemplate(key);
            var existing = await context.NotificationTemplates.FirstOrDefaultAsync(t => t.Key == key, ct);

            if (existing is null)
            {
                context.NotificationTemplates.Add(NotificationTemplate.Create(key, subject, body, true, nowUtc));
            }
            else
            {
                existing.UpdateContent(subject, body, true, nowUtc);
            }
        }

        await context.SaveChangesAsync(ct);
    }
}
