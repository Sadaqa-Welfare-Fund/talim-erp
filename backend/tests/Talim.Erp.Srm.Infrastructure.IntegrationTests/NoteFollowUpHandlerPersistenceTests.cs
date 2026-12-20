using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Features.Notes.Commands.CreateNote;
using Talim.Erp.Srm.Application.Features.Notes.Mappers;
using Talim.Erp.Srm.Application.Features.Notes.Queries.ListNotes;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The one write in the module that produces two aggregates — real handler, real repositories, real Postgres.
/// <para>
/// This composition is the only one that can see what the change actually claims. A unit test with mocked
/// repositories proves the handler <em>called</em> two <c>AddAsync</c>es; it cannot prove both rows land, that
/// the task's foreign key names a note that exists by the time the insert runs, or that a rejected follow-up
/// leaves nothing behind. Those are database facts.
/// </para>
/// </summary>
public sealed class NoteFollowUpHandlerPersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 8, 10, 9, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _partnerId;
    private Guid _taskTypeId;
    private readonly Guid _authorId = Guid.NewGuid();

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
        await SeedAsync();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    private async Task SeedAsync()
    {
        await using var context = CreateContext();
        var country = Country.Create($"Kenya-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var city = City.Create(country.Id, $"Nairobi-{Guid.NewGuid():N}");
        var partnerType = PartnerType.Create($"NGO-{Guid.NewGuid():N}");
        var taskType = TaskType.Create($"Follow-up-{Guid.NewGuid():N}");
        context.Countries.Add(country);
        context.Cities.Add(city);
        context.PartnerTypes.Add(partnerType);
        context.TaskTypes.Add(taskType);
        await context.SaveChangesAsync();

        var partner = PartnerTestData.ValidPartner(country.Id, city.Id, partnerType.Id, "Acme Relief");
        context.Partners.Add(partner);
        await context.SaveChangesAsync();

        (_partnerId, _taskTypeId) = (partner.Id, taskType.Id);
    }

    /// <summary>`EfRepository.SaveChangesAsync` only stages — `TransactionBehavior` owns the real save, and
    /// these tests call the handler directly rather than through the pipeline. A test that skips this asserts
    /// on nothing.</summary>
    private static Task SaveAsync(SrmDbContext context) => context.SaveChangesAsync();

    private CreateNoteCommandHandler Handler(SrmDbContext context, IUserDirectory users) => new(
        new NoteRepository(context),
        new TaskTypeRepository(context),
        users,
        new PartnerRepository(context),
        new CampaignRepository(context),
        new ProjectRepository(context),
        new ContactRepository(context),
        new TaskRepository(context),
        new NoteReferenceNameResolver(
            new NoUserNames(),
            new PartnerRepository(context), new CampaignRepository(context), new ProjectRepository(context),
            new ContactRepository(context), new TaskRepository(context), new TagRepository(context),
            new DocumentRepository(context), new DocumentTypeRepository(context)),
        new FakeTimeProvider(Now),
        new TagRepository(context),
        new DocumentRepository(context));

    private CreateNoteCommand Command(NoteFollowUpInput? followUp, bool isIncident = false) => new(
        "Delivery van turned away at the border.", _authorId,
        PartnerId: _partnerId, IsIncident: isIncident, FollowUp: followUp);

    private NoteFollowUpInput FollowUp(Guid? taskTypeId = null, string? priority = null) => new(
        "Chase the border refusal", Now.AddDays(7), taskTypeId ?? _taskTypeId, _authorId, priority);

    [Fact]
    public async Task A_note_with_a_follow_up_commits_both_rows()
    {
        Guid noteId;

        await using (var context = CreateContext())
        {
            var result = await Handler(context, new EveryUserActive())
                .Handle(Command(FollowUp(), isIncident: true), CancellationToken.None);

            Assert.Equal(ResultStatus.Ok, result.Status);
            await SaveAsync(context);
            noteId = result.Value.Id;
        }

        await using (var verify = CreateContext())
        {
            var note = await verify.Notes.SingleAsync(n => n.Id == noteId);
            Assert.True(note.IsIncident);
            Assert.True(note.FollowUpRequired);

            var task = await verify.Tasks.SingleAsync(t => t.SourceNoteId == noteId);
            Assert.Equal("Chase the border refusal", task.Title);
            Assert.Equal(_partnerId, task.PartnerId);
            Assert.Equal(TaskItemPriority.Medium, task.Priority);
            Assert.Equal(TaskItemStatus.Pending, task.Status);
            // The note is the description; SourceNoteId is what carries it.
            Assert.Null(task.Description);
        }
    }

    /// <summary>
    /// The atomicity claim, against the database rather than against a mock: a follow-up naming a task type
    /// that does not exist leaves NO note behind, not merely no task.
    /// </summary>
    [Fact]
    public async Task A_rejected_follow_up_leaves_neither_row()
    {
        await using (var context = CreateContext())
        {
            var result = await Handler(context, new EveryUserActive())
                .Handle(Command(FollowUp(taskTypeId: Guid.NewGuid())), CancellationToken.None);

            Assert.Equal(ResultStatus.Invalid, result.Status);
            await SaveAsync(context);
        }

        await using (var verify = CreateContext())
        {
            Assert.False(await verify.Notes.AnyAsync());
            Assert.False(await verify.Tasks.AnyAsync());
        }
    }

    [Fact]
    public async Task A_note_with_no_follow_up_writes_no_task()
    {
        await using (var context = CreateContext())
        {
            var result = await Handler(context, new EveryUserActive())
                .Handle(Command(followUp: null), CancellationToken.None);

            Assert.Equal(ResultStatus.Ok, result.Status);
            await SaveAsync(context);
        }

        await using (var verify = CreateContext())
        {
            var note = await verify.Notes.SingleAsync();
            Assert.False(note.FollowUpRequired);
            Assert.False(await verify.Tasks.AnyAsync());
        }
    }

    /// <summary>
    /// The read side, end to end: the list resolves the follow-up for the page it just wrote, carrying the
    /// task's title and its status rather than a bare id.
    /// </summary>
    [Fact]
    public async Task The_list_carries_the_follow_up_and_both_flags()
    {
        await using (var context = CreateContext())
        {
            var result = await Handler(context, new EveryUserActive())
                .Handle(Command(FollowUp(priority: "High"), isIncident: true), CancellationToken.None);

            Assert.Equal(ResultStatus.Ok, result.Status);
            await SaveAsync(context);
        }

        await using (var reading = CreateContext())
        {
            var page = await ListHandler(reading).Handle(
                new ListNotesQuery(PageNumber: 1, PageSize: 10), CancellationToken.None);

            var note = Assert.Single(page.Value.Items);
            Assert.True(note.IsIncident);
            Assert.True(note.FollowUpRequired);

            Assert.NotNull(note.FollowUp);
            Assert.Equal("Chase the border refusal", note.FollowUp.Title);
            Assert.Equal(TaskItemStatus.Pending.Id, note.FollowUp.Status.Id);
        }
    }

    /// <summary>
    /// The state the aggregate deliberately allows, reached the only way production can reach it: the note
    /// recorded a required follow-up and the task that answered it is no longer there. The flag stays true and
    /// the reference is absent — the note is not rewritten to say nothing was needed.
    /// </summary>
    [Fact]
    public async Task A_note_whose_follow_up_task_is_gone_still_reports_that_one_was_required()
    {
        Guid noteId;

        await using (var context = CreateContext())
        {
            var result = await Handler(context, new EveryUserActive())
                .Handle(Command(FollowUp()), CancellationToken.None);
            await SaveAsync(context);
            noteId = result.Value.Id;
        }

        await using (var removing = CreateContext())
        {
            removing.Tasks.Remove(await removing.Tasks.SingleAsync(t => t.SourceNoteId == noteId));
            await removing.SaveChangesAsync();
        }

        await using (var reading = CreateContext())
        {
            // Through the list handler rather than the mapper directly: the mapper is internal, and the read
            // path is what a client sees anyway.
            var page = await ListHandler(reading).Handle(
                new ListNotesQuery(PageNumber: 1, PageSize: 10), CancellationToken.None);

            var note = Assert.Single(page.Value.Items);
            Assert.Equal(noteId, note.Id);
            Assert.True(note.FollowUpRequired);
            Assert.Null(note.FollowUp);
        }
    }

    private static ListNotesQueryHandler ListHandler(SrmDbContext context) => new(
        new NoteRepository(context),
        new NoteReferenceNameResolver(
            new NoUserNames(),
            new PartnerRepository(context), new CampaignRepository(context), new ProjectRepository(context),
            new ContactRepository(context), new TaskRepository(context), new TagRepository(context),
            new DocumentRepository(context), new DocumentTypeRepository(context)));

    /// <summary>A user seam that says yes to everyone. This suite stands up no Identity tables, and what is
    /// under test is the pair of rows rather than whether a user exists — <see cref="NoUserNames"/>'s
    /// reasoning, for the other half of the identity boundary.</summary>
    private sealed class EveryUserActive : IUserDirectory
    {
        public Task<bool> IsActiveUserAsync(Guid localUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
