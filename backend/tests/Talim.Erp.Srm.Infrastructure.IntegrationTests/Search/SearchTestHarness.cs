using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.SharedKernel.Events;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Interceptors;
using Talim.Erp.SharedKernel.Persistence;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Events;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Documents.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Events;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Infrastructure.Search;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests.Search;

/// <summary>The ids (and a few values) of one seeded record per searchable type.</summary>
internal sealed record SearchSeedRecords(
    Guid Partner, Guid Contact, Guid Campaign, Guid Project, Guid Task, Guid Note, Guid Document,
    Guid ManagerUserId, Guid AssigneeUserId, Guid AuthorUserId, Guid UploaderUserId, string ProjectCode);

/// <summary>
/// The search tests' shared composition over a <see cref="SearchCaptureFixture"/> database: contexts with the real
/// soft-delete and audit interceptors (with or without the change capture), a hand-built
/// <see cref="TransactionBehavior{TRequest,TResponse}"/> with the projection participant — the chain the gateway
/// wires — and a seed of one record per searchable type.
/// </summary>
internal sealed class SearchTestHarness(SearchCaptureFixture world)
{
    public static readonly DateTimeOffset T0 = new(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private static int _projectSequence;

    private readonly SearchChangeCaptureInterceptor _capture = new();

    public SrmDbContext CreatePlainContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(world.ConnectionString).Options);

    /// <summary>A context with the soft-delete and audit interceptors; <paramref name="capture"/> adds the search
    /// change capture first or last in the chain, or not at all (seeding "behind the index's back").</summary>
    public SrmDbContext CreateContext(DateTimeOffset now, CaptureMode capture = CaptureMode.Last)
    {
        var user = new StubCurrentUser();
        var clock = new FixedClock(now);
        var softDelete = new SoftDeleteInterceptor(user, clock);
        var audit = new AuditableEntityInterceptor(user, clock);
        IInterceptor[] chain = capture switch
        {
            CaptureMode.First => [_capture, softDelete, audit],
            CaptureMode.Last => [softDelete, audit, _capture],
            _ => [softDelete, audit],
        };

        return new SrmDbContext(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql(world.ConnectionString)
            .AddInterceptors(chain)
            .Options);
    }

    /// <summary>Runs <paramref name="stage"/> as a command through the transaction behavior.</summary>
    public async Task RunAsync(
        Func<SrmDbContext, Task> stage,
        DateTimeOffset now,
        CaptureMode capture = CaptureMode.Last,
        Func<SrmDbContext, IEnumerable<IPreCommitParticipant>>? participants = null)
    {
        await using var context = CreateContext(now, capture);
        var behavior = new TransactionBehavior<SearchCaptureTestCommand, Result>(
            [context],
            new RatingProjectionDispatcher(context),
            [],
            participants?.Invoke(context) ?? [new SearchProjectionParticipant()],
            new PostCommitActions(),
            NullLogger<TransactionBehavior<SearchCaptureTestCommand, Result>>.Instance);

        await behavior.Handle(
            new SearchCaptureTestCommand(),
            async (_, _) =>
            {
                await stage(context);
                return Result.Success();
            },
            CancellationToken.None);
    }

    /// <summary>Saves <paramref name="stage"/> with no change capture and no transaction behavior: the source rows
    /// change and the index does not.</summary>
    public async Task SeedWithoutCaptureAsync(Func<SrmDbContext, Task> stage, DateTimeOffset now)
    {
        await using var context = CreateContext(now, CaptureMode.None);
        await stage(context);
        await context.SaveChangesAsync();
    }

    public async Task<SearchDocument?> RowAsync(string entityType, Guid id)
    {
        await using var context = CreatePlainContext();
        return await context.SearchDocuments.AsNoTracking()
            .SingleOrDefaultAsync(d => d.EntityType == entityType && d.EntityId == id);
    }

    public async Task<SearchDocument> RequiredRowAsync(string entityType, Guid id) =>
        await RowAsync(entityType, id) ?? throw new Xunit.Sdk.XunitException($"No {entityType} row for {id}.");

    public PartnerAggregate NewPartner(string? name = null) =>
        PartnerTestData.ValidPartner(
            world.CountryId, world.CityId, world.PartnerTypeId, name ?? $"Acme-{Guid.NewGuid():N}", T0);

    /// <summary>Creates one record per searchable type through the behavior (so the index follows).</summary>
    public Task<SearchSeedRecords> CreateAllAsync(CaptureMode capture = CaptureMode.Last) =>
        CreateAllAsync(stage => RunAsync(stage, T0, capture));

    /// <summary>Creates one record per searchable type with the capture off (the index does not follow).</summary>
    public Task<SearchSeedRecords> CreateAllWithoutCaptureAsync() =>
        CreateAllAsync(stage => SeedWithoutCaptureAsync(stage, T0));

    private async Task<SearchSeedRecords> CreateAllAsync(Func<Func<SrmDbContext, Task>, Task> save)
    {
        var managerUserId = Guid.NewGuid();
        var assigneeUserId = Guid.NewGuid();
        var authorUserId = Guid.NewGuid();
        var uploaderUserId = Guid.NewGuid();
        var sequence = Interlocked.Increment(ref _projectSequence);
        var code = $"2026-SRCH-{Guid.NewGuid():N}"[..30];

        var partner = NewPartner();
        partner.SetCountries([world.CountryId, world.OtherCountryId]);
        partner.SetTags([world.Red, world.Blue]);

        var contact = ContactTestData.ValidContact(world.CountryId, world.CityId, $"Amina-{Guid.NewGuid():N}");
        contact.SetTags([world.Green]);
        contact.LinkToPartner(partner.Id, T0);

        var campaign = Campaign.Create(
            $"Winter-{Guid.NewGuid():N}", T0, world.CampaignTypeId, CampaignPeriod.Create(T0, T0.AddMonths(3)));
        campaign.SetDescription("Blankets for the highlands");
        campaign.SetManager(managerUserId, T0);
        campaign.SetTags([world.Red]);

        var project = ProjectAggregate.Create(
            $"Wells-{Guid.NewGuid():N}", code, 2026, sequence, T0, world.ProjectTypeId, campaign.Id, partner.Id,
            world.CountryId, ProjectPeriod.Create(T0, T0.AddMonths(6)), ProjectPriority.High, world.CurrencyId, 1m);
        project.SetTags([world.Blue]);

        var task = TaskItem.Create(
            $"Call-{Guid.NewGuid():N}", T0.AddDays(7), T0, world.TaskTypeId, assigneeUserId, TaskItemPriority.Urgent,
            "Ring the field office", projectId: project.Id);
        task.SetTags([world.Green]);

        var note = Note.Create(
            "The kickoff went well.", authorUserId, partnerId: partner.Id, tagIds: [world.Red, world.Blue]);

        var document = Document.Create(
            $"Report-{Guid.NewGuid():N}", world.DocumentTypeId, $"key/{Guid.NewGuid():N}", "report.pdf",
            "application/pdf", 1024, uploaderUserId, "Quarterly field report", campaignId: campaign.Id,
            tagIds: [world.Red, world.Green]);

        await save(context =>
        {
            context.Partners.Add(partner);
            context.Contacts.Add(contact);
            context.Campaigns.Add(campaign);
            context.Projects.Add(project);
            context.Set<TaskItem>().Add(task);
            context.Set<Note>().Add(note);
            context.Set<Document>().Add(document);
            return Task.CompletedTask;
        });

        return new SearchSeedRecords(
            partner.Id, contact.Id, campaign.Id, project.Id, task.Id, note.Id, document.Id,
            managerUserId, assigneeUserId, authorUserId, uploaderUserId, code);
    }

    /// <summary>Where the change capture sits in a context's interceptor chain, if anywhere.</summary>
    public enum CaptureMode
    {
        First,
        Last,
        None,
    }

    /// <summary>Routes the rating event to the real score projection handler over the command's own context, as
    /// the gateway's Mediator would; every other event is ignored.</summary>
    private sealed class RatingProjectionDispatcher(SrmDbContext context) : IDomainEventDispatcher
    {
        public async Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
        {
            foreach (var domainEvent in domainEvents)
            {
                if (domainEvent is PartnerAssessmentRatingRecordedDomainEvent recorded)
                {
                    var projector = new PartnerAssessmentScoreProjector(
                        new PartnerRepository(context),
                        new PartnerAssessmentRatingRepository(context),
                        NullLogger<PartnerAssessmentScoreProjector>.Instance);
                    await new PartnerAssessmentRatingRecordedDomainEventHandler(projector)
                        .Handle(recorded, cancellationToken);
                }
            }
        }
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
