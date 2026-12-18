using Microsoft.EntityFrameworkCore;
using Wolverine.EntityFrameworkCore;
using Talim.Erp.SharedKernel.Persistence;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using TagAggregate = Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates.Tag;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Languages;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Infrastructure.Search;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Infrastructure.Persistence;

public sealed class SrmDbContext : DbContext, IModuleDbContext
{
    public SrmDbContext(DbContextOptions<SrmDbContext> options)
        : base(options)
    {
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.ApplyUtcDateTimeOffsetConversions();
    }

    DbContext IModuleDbContext.Instance => this;

    /// <summary>
    /// Searchable records this unit of work has written and the search projection has not yet rewritten. Filled by
    /// <see cref="SearchChangeCaptureInterceptor"/> on every save, cleared when a transaction starts, and drained by
    /// the pre-commit projection. Owned by the context instance so a singleton interceptor holds no state.
    /// </summary>
    internal HashSet<SearchKey> PendingSearchKeys { get; } = [];

    public DbSet<PartnerAggregate> Partners => Set<PartnerAggregate>();

    public DbSet<PartnerActivityLog> PartnerActivityLogs => Set<PartnerActivityLog>();

    public DbSet<ContactAggregate> Contacts => Set<ContactAggregate>();

    public DbSet<Campaign> Campaigns => Set<Campaign>();

    public DbSet<CampaignActivityLog> CampaignActivityLogs => Set<CampaignActivityLog>();

    public DbSet<Project> Projects => Set<Project>();

    public DbSet<ProjectActivityLog> ProjectActivityLogs => Set<ProjectActivityLog>();

    public DbSet<ProjectCodeSequence> ProjectCodeSequences => Set<ProjectCodeSequence>();

    /// <summary>Global-search projection. Written only by SQL; never <c>Add</c>ed through this set.</summary>
    public DbSet<SearchDocument> SearchDocuments => Set<SearchDocument>();

    /// <summary>Maps to <c>public.srm_search_normalize</c> (lower + pinned unaccent). Server-side only.</summary>
    [DbFunction("srm_search_normalize", "public")]
    public static string SearchNormalize(string value) =>
        throw new NotSupportedException("Translated to SQL only.");

    /// <summary>Maps to pg_trgm <c>word_similarity</c>. Server-side only.</summary>
    [DbFunction("word_similarity", IsBuiltIn = true)]
    public static double WordSimilarity(string query, string text) =>
        throw new NotSupportedException("Translated to SQL only.");

    public DbSet<Country> Countries => Set<Country>();

    public DbSet<Language> Languages => Set<Language>();

    public DbSet<ProgramArea> ProgramAreas => Set<ProgramArea>();

    public DbSet<PartnerType> PartnerTypes => Set<PartnerType>();

    /// <summary>The per-partner-type evaluation criteria. Unlike the other catalogues this one is owned by a
    /// parent — every row carries the FK of the partner type it evaluates.</summary>
    public DbSet<AssessmentCriterion> AssessmentCriteria => Set<AssessmentCriterion>();
    public DbSet<City> Cities => Set<City>();

    public DbSet<CampaignType> CampaignTypes => Set<CampaignType>();

    public DbSet<RedFlag> RedFlags => Set<RedFlag>();

    public DbSet<ProjectType> ProjectTypes => Set<ProjectType>();

    public DbSet<Currency> Currencies => Set<Currency>();

    public DbSet<TaskType> TaskTypes => Set<TaskType>();

    public DbSet<TagAggregate> Tags => Set<TagAggregate>();

    // The set is named for the concept, not the class: the aggregate is TaskItem only because
    // System.Threading.Tasks.Task owns the short name.
    public DbSet<TaskItem> Tasks => Set<TaskItem>();

    public DbSet<TaskActivityLog> TaskActivityLogs => Set<TaskActivityLog>();

    // The first soft-deletable set in this module: ApplySoftDeleteFilters below adds the IsDeleted filter, so
    // every read through here already excludes retracted notes.
    public DbSet<Note> Notes => Set<Note>();

    /// <summary>One judgement per row, against one of the rated partner's own type's criteria. Soft-deletable
    /// like Notes: a retracted rating leaves every read through here, which is what keeps the score arithmetic
    /// that reads these rows unaware retraction exists.</summary>
    public DbSet<PartnerAssessmentRating> PartnerAssessmentRatings => Set<PartnerAssessmentRating>();

    public DbSet<DocumentType> DocumentTypes => Set<DocumentType>();

    // Soft-deletable, like Notes: ApplySoftDeleteFilters below hides a removed document from every read. The
    // bytes it points at are deleted separately, after the removal commits.
    public DbSet<Document> Documents => Set<Document>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SrmDbContext).Assembly);
        modelBuilder.ApplySoftDeleteFilters();

        // Co-locate the Wolverine durable outbox tables in this module's own database so integration
        // events commit in the SAME transaction as the business data (a true transactional outbox).
        // Guarded to Npgsql: the SQLite-based integration tests must not create these Postgres-specific tables.
        if (Database.IsNpgsql())
        {
            // Deliberately unqualified: the snapshot drops the default schema, so ("public", ...) leaves the model
            // perpetually "pending" (PendingModelChangesWarning). CREATE EXTENSION installs into the first
            // search_path schema (public on our servers); the normaliser pins public.unaccent explicitly.
            modelBuilder.HasPostgresExtension("pg_trgm");
            modelBuilder.HasPostgresExtension("unaccent");
            modelBuilder.MapWolverineEnvelopeStorage("wolverine");
        }
    }
}
