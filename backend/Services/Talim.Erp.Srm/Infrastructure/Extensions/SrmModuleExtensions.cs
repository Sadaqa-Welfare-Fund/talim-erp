using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Wolverine.EntityFrameworkCore;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.SharedKernel.HealthChecks;
using Talim.Erp.SharedKernel.Persistence;
using Talim.Erp.SharedKernel.Storage;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Application.Features.Partners.Commands.CreatePartner;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Events;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Infrastructure.Search;

namespace Talim.Erp.Srm.Infrastructure.Extensions;

/// <summary>Composition helpers for wiring the Srm module into the hosting application.</summary>
public static class SrmModuleExtensions
{
    private const string DatabaseResourceName = "srmdb";

    public static IHostApplicationBuilder AddSrmModuleServices(
        this IHostApplicationBuilder builder,
        ILogger logger)
    {
        // Declare the permission keys this module enforces; the reconciler seeds them as IsSystem records.
        builder.Services.AddSingleton<IModulePermissionManifest, SrmPermissionManifest>();

        // Register with Wolverine's EF Core integration so this module's database hosts its OWN durable
        // outbox tables (see SrmDbContext.OnModelCreating), giving a true transactional outbox. The
        // (IServiceProvider, options) overload keeps attaching the SharedKernel save interceptors (audit +
        // concurrency) — EF Core does NOT auto-discover IInterceptor services from DI.
        //
        // The search change capture is attached to THIS context only, after the global interceptors, and is
        // deliberately not registered as an IInterceptor: it must never see another module's context. Stateless
        // (the pending keys live on the SrmDbContext instance), so a singleton is safe.
        var connectionString = builder.Configuration[$"ConnectionStrings:{DatabaseResourceName}"];
        builder.Services.AddSingleton<SearchChangeCaptureInterceptor>();
        builder.Services.AddDbContextWithWolverineIntegration<SrmDbContext>((sp, options) => options
            .UseNpgsql(connectionString)
            .AddInterceptors(sp.GetServices<IInterceptor>())
            .AddInterceptors(sp.GetRequiredService<SearchChangeCaptureInterceptor>()));

        // Projects the captured keys into SearchDocuments inside TransactionBehavior's transaction, just before
        // commit. Scoped like the context it writes through; a no-op for every other module's context.
        builder.Services.AddScoped<IPreCommitParticipant, SearchProjectionParticipant>();

        // Fills and repairs SearchDocuments from source (the same projection SQL), shortly after start and again
        // after the rolling-deploy window; one replica at a time. Delays and batch size: the "Search" section.
        builder.Services.AddOptions<SearchOptions>()
            .Bind(builder.Configuration.GetSection(SearchOptions.SectionName))
            .Validate(o => o.RebuildBatchSize > 0, "Search:RebuildBatchSize must be positive.")
            .Validate(
                o => o.RebuildInitialDelay >= TimeSpan.Zero && o.RebuildDelayAfterStartup >= TimeSpan.Zero
                    && o.RebuildInitialDelay <= SearchOptions.MaxRebuildDelay
                    && o.RebuildDelayAfterStartup <= SearchOptions.MaxRebuildDelay,
                "Search rebuild delays must be between zero and one day.")
            .ValidateOnStart();
        builder.Services.AddScoped<ISearchIndexRebuilder, SearchIndexRebuilder>();
        builder.Services.AddHostedService<SearchIndexRebuildHostedService>();

        // The read side of global search: matching, ranking, facets and ancestry over SearchDocuments.
        builder.Services.AddScoped<ISearchReadRepository, SearchReadRepository>();
        builder.Services.AddScoped<ISearchHitNamer, SearchHitNamer>();
        builder.Services.AddScoped<ISearchFacetNamer, SearchFacetNamer>();

        // Aspire Npgsql enrichment. Retry disabled: the transactional-outbox flow uses user-initiated
        // transactions (TransactionBehavior) which Npgsql's retrying execution strategy forbids. The
        // explicit DbContextHealthCheck ("srm-db") below covers connectivity.
        builder.EnrichNpgsqlDbContext<SrmDbContext>(settings =>
        {
            settings.DisableRetry = true;
            settings.DisableHealthChecks = true;
        });

        builder.Services.AddScoped<IModuleDbContext>(sp => sp.GetRequiredService<SrmDbContext>());

        // Scoped, like the repositories and for the same reason: it reads the change tracker of the very
        // DbContext the request's aggregates were loaded into, so it has to be the same instance.
        builder.Services.AddScoped<IAggregateChangeProbe, AggregateChangeProbe>();

        builder.Services.AddScoped<IPartnerRepository, PartnerRepository>();
        builder.Services.AddScoped<IPartnerActivityLogRepository, PartnerActivityLogRepository>();
        builder.Services.AddScoped<IContactRepository, ContactRepository>();
        builder.Services.AddScoped<IContactActivityLogRepository, ContactActivityLogRepository>();
        builder.Services.AddScoped<ICampaignRepository, CampaignRepository>();
        builder.Services.AddScoped<ICampaignActivityLogRepository, CampaignActivityLogRepository>();
        builder.Services.AddScoped<IProjectRepository, ProjectRepository>();
        builder.Services.AddScoped<IProjectActivityLogRepository, ProjectActivityLogRepository>();
        builder.Services.AddScoped<IProjectCodeSequenceRepository, ProjectCodeSequenceRepository>();
        builder.Services.AddScoped<Application.Features.Projects.Services.IProjectCodeGenerator, Application.Features.Projects.Services.ProjectCodeGenerator>();

        // Catalogue aggregates share the generic CatalogueRepository<T> implementation but each exposes a
        // bespoke interface (AGENTS.md rule #4 — handlers depend on the bespoke interface, never a raw
        // IRepository<T>). Register one per catalogue.
        builder.Services.AddScoped<ICountryRepository, CountryRepository>();
        builder.Services.AddScoped<ILanguageRepository, LanguageRepository>();
        builder.Services.AddScoped<IProgramAreaRepository, ProgramAreaRepository>();
        builder.Services.AddScoped<IPartnerTypeRepository, PartnerTypeRepository>();
        builder.Services.AddScoped<IAssessmentCriterionRepository, AssessmentCriterionRepository>();
        builder.Services.AddScoped<ICityRepository, CityRepository>();
        builder.Services.AddScoped<ICampaignTypeRepository, CampaignTypeRepository>();
        builder.Services.AddScoped<IProjectTypeRepository, ProjectTypeRepository>();
        builder.Services.AddScoped<ICurrencyRepository, CurrencyRepository>();
        builder.Services.AddScoped<IRedFlagRepository, RedFlagRepository>();
        builder.Services.AddScoped<ITaskTypeRepository, TaskTypeRepository>();
        builder.Services.AddScoped<ITagRepository, TagRepository>();
        builder.Services.AddScoped<ITaskRepository, TaskRepository>();
        builder.Services.AddScoped<ITaskActivityLogRepository, TaskActivityLogRepository>();
        builder.Services.AddScoped<INoteRepository, NoteRepository>();
        builder.Services.AddScoped<IPartnerAssessmentRatingRepository, PartnerAssessmentRatingRepository>();
        builder.Services.AddScoped<IPartnerAssessmentScoreProjector, PartnerAssessmentScoreProjector>();
        builder.Services.AddScoped<
            IPartnerAssessmentRatingReferenceNameResolver, PartnerAssessmentRatingReferenceNameResolver>();
        builder.Services.AddScoped<IDocumentTypeRepository, DocumentTypeRepository>();
        builder.Services.AddScoped<IDocumentRepository, DocumentRepository>();

        // Blob storage for document content, over the module's own private container.
        //
        // Singleton, deliberately: the factory shares one BlobServiceClient across the process for connection
        // pooling, and the service instance caches whether the container has been ensured — both are wasted if
        // a new instance is built per request. (TALIM registers its equivalent as Scoped and, because that
        // implementation builds its client in its own constructor, pays for a fresh BlobServiceClient on every
        // request. Not copied.)
        builder.Services.AddSingleton(sp => FileStorageServiceExtensions.CreateFileStorageService(
            builder.Configuration,
            "srm-documents",
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<ILogger<AzureBlobStorageService>>()));

        // Resolves a partner's catalogue references to their names, so a response can carry { id, name } while
        // the aggregate keeps referencing by id alone. Shared by every handler that returns a full PartnerDto.
        builder.Services.AddScoped<IPartnerCatalogueNameResolver, PartnerCatalogueNameResolver>();
        builder.Services.AddScoped<IContactCatalogueNameResolver, ContactCatalogueNameResolver>();
        builder.Services.AddScoped<ICampaignCatalogueNameResolver, CampaignCatalogueNameResolver>();
        builder.Services.AddScoped<Application.Features.Projects.Mappers.IProjectCatalogueNameResolver, Application.Features.Projects.Mappers.ProjectCatalogueNameResolver>();
        builder.Services.AddScoped<Application.Features.Tasks.Mappers.ITaskCatalogueNameResolver, Application.Features.Tasks.Mappers.TaskCatalogueNameResolver>();
        builder.Services.AddScoped<Application.Features.Notes.Mappers.INoteReferenceNameResolver, Application.Features.Notes.Mappers.NoteReferenceNameResolver>();
        builder.Services.AddScoped<Application.Features.Documents.Mappers.IDocumentReferenceNameResolver, Application.Features.Documents.Mappers.DocumentReferenceNameResolver>();

        // Names the actor behind a page of activity rows. One registration for all five logs, unlike the
        // per-slice resolvers above: those each resolve four to six kinds of reference particular to their
        // aggregate, this resolves one kind out of the audit stamp, and the five logs' rows are identical in
        // shape. Lives in Application.Common for that reason — deliberately not a Features.Activity namespace,
        // which would read as the unified trail returning.
        builder.Services.AddScoped<Application.Common.IActivityActorNameResolver, Application.Common.ActivityActorNameResolver>();
        builder.Services.AddScoped<IInteractionEntityNameResolver, InteractionEntityNameResolver>();

        // Mediator is registered ONCE by the gateway (AddMediatorServices); its source generator discovers
        // this module's handlers via the gateway's project reference. A per-module AddMediator() here would
        // create a competing dispatcher and a first-wins IMediator that breaks cross-module routing.
        builder.Services.AddValidatorsFromAssembly(typeof(CreatePartnerCommand).Assembly);

        builder.Services.AddHealthChecks()
            .AddCheck<DbContextHealthCheck<SrmDbContext>>("srm-db");

        logger.LogInformation("Srm module services registered");

        return builder;
    }

    /// <summary>Ensures the srm database exists (applies migrations).</summary>
    public static async Task<WebApplication> EnsureSrmModuleDatabaseAsync(this WebApplication app)
    {
        await MigrationRunner.RunForModuleAsync<SrmDbContext>(
            app.Services,
            app.Lifetime,
            loggerCategory: "SrmDatabase");

        return app;
    }
}
