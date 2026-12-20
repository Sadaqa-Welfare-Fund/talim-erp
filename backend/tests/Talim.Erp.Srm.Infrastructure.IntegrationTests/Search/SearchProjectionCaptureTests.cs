using System.Text.RegularExpressions;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.SharedKernel.Persistence;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Infrastructure.Search;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests.Search;

/// <summary>Test-only command driven through a hand-built <see cref="TransactionBehavior{TRequest,TResponse}"/>.</summary>
public sealed class SearchCaptureTestCommand : IMessage, ITransactional;

/// <summary>One Postgres container and one set of catalogue rows for the whole class: every test writes its own
/// aggregates and asserts only on their ids.</summary>
public sealed class SearchCaptureFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public string ConnectionString => _db.GetConnectionString();

    public Guid CountryId { get; private set; }
    public Guid OtherCountryId { get; private set; }
    public Guid CityId { get; private set; }
    public Guid PartnerTypeId { get; private set; }
    public Guid CriterionId { get; private set; }
    public Guid CampaignTypeId { get; private set; }
    public Guid ProjectTypeId { get; private set; }
    public Guid CurrencyId { get; private set; }
    public Guid TaskTypeId { get; private set; }
    public Guid DocumentTypeId { get; private set; }
    public Guid Red { get; private set; }
    public Guid Blue { get; private set; }
    public Guid Green { get; private set; }

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = new SrmDbContext(
            new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(ConnectionString).Options);
        await context.Database.MigrateAsync();

        var country = Country.Create($"Kenya-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var other = Country.Create($"Uganda-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var city = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var partnerType = PartnerType.Create($"NGO-{Guid.NewGuid():N}");
        var campaignType = CampaignType.Create($"Appeal-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var projectType = ProjectType.Create($"Relief-{Guid.NewGuid():N}");
        var currency = Currency.Create(TestCatalogueCode.Next(), "US Dollar");
        var taskType = TaskType.Create($"Call-{Guid.NewGuid():N}");
        var documentType = DocumentType.Create($"Report-{Guid.NewGuid():N}");
        var red = Tag.Create($"Red-{Guid.NewGuid():N}");
        var blue = Tag.Create($"Blue-{Guid.NewGuid():N}");
        var green = Tag.Create($"Green-{Guid.NewGuid():N}");
        context.Countries.AddRange(country, other);
        context.Cities.Add(city);
        context.PartnerTypes.Add(partnerType);
        context.CampaignTypes.Add(campaignType);
        context.ProjectTypes.Add(projectType);
        context.Currencies.Add(currency);
        context.TaskTypes.Add(taskType);
        context.DocumentTypes.Add(documentType);
        context.Tags.AddRange(red, blue, green);
        await context.SaveChangesAsync();

        var criterion = AssessmentCriterion.Create(partnerType.Id, "Communication");
        context.AssessmentCriteria.Add(criterion);
        await context.SaveChangesAsync();

        CountryId = country.Id;
        OtherCountryId = other.Id;
        CityId = city.Id;
        PartnerTypeId = partnerType.Id;
        CriterionId = criterion.Id;
        CampaignTypeId = campaignType.Id;
        ProjectTypeId = projectType.Id;
        CurrencyId = currency.Id;
        TaskTypeId = taskType.Id;
        DocumentTypeId = documentType.Id;
        (Red, Blue, Green) = (red.Id, blue.Id, green.Id);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();
}

/// <summary>
/// The projection end to end: commands run through a hand-built <see cref="TransactionBehavior{TRequest,TResponse}"/>
/// over an SRM context carrying the real soft-delete and audit interceptors, the change capture and the projection
/// participant — the composition the gateway wires — and the assertions read <c>SearchDocuments</c> back from a
/// plain context.
/// </summary>
public sealed class SearchProjectionCaptureTests(SearchCaptureFixture world) : IClassFixture<SearchCaptureFixture>
{
    private static readonly DateTimeOffset T0 = SearchTestHarness.T0;
    private static readonly DateTimeOffset T1 = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset T2 = new(2026, 3, 3, 9, 0, 0, TimeSpan.Zero);

    private readonly SearchTestHarness _harness = new(world);

    public enum CaptureOrder
    {
        CaptureFirst,
        CaptureLast,
    }

    // ── Composition and seeding (shared with the rebuild tests through SearchTestHarness) ──

    private static SearchTestHarness.CaptureMode Mode(CaptureOrder order) =>
        order == CaptureOrder.CaptureFirst ? SearchTestHarness.CaptureMode.First : SearchTestHarness.CaptureMode.Last;

    private SrmDbContext CreatePlainContext() => _harness.CreatePlainContext();

    private Task RunAsync(
        Func<SrmDbContext, Task> stage,
        DateTimeOffset now,
        CaptureOrder order = CaptureOrder.CaptureLast,
        Func<SrmDbContext, IEnumerable<IPreCommitParticipant>>? participants = null) =>
        _harness.RunAsync(stage, now, Mode(order), participants);

    private Task<SearchDocument?> RowAsync(string entityType, Guid id) => _harness.RowAsync(entityType, id);

    private Task<SearchDocument> RequiredRowAsync(string entityType, Guid id) =>
        _harness.RequiredRowAsync(entityType, id);

    private PartnerAggregate NewPartner(string? name = null) => _harness.NewPartner(name);

    private Task<SearchSeedRecords> CreateAllAsync(CaptureOrder order = CaptureOrder.CaptureLast) =>
        _harness.CreateAllAsync(Mode(order));

    private static Guid[] Sorted(params Guid[] ids) => ids.Order().ToArray();

    // ── Tests ────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Create_writes_one_row_per_type_with_the_mapped_columns()
    {
        var r = await CreateAllAsync();

        var partner = await RequiredRowAsync("Partners", r.Partner);
        Assert.StartsWith("Acme-", partner.Title);
        Assert.Equal("Draft", partner.Status);
        Assert.Equal(world.PartnerTypeId, partner.TypeId);
        Assert.Equal(Sorted(world.CountryId, world.OtherCountryId), partner.CountryIds);
        Assert.Equal(Sorted(world.Red, world.Blue), partner.TagIds);
        Assert.Null(partner.ResponsibleUserId);
        Assert.Null(partner.PartnerId);
        Assert.Contains("hi@acme.org", partner.Body);
        Assert.Equal(T0, partner.CreatedOnUtc);
        Assert.Equal(T0, partner.UpdatedOnUtc);

        var contact = await RequiredRowAsync("Contacts", r.Contact);
        Assert.Equal("Active", contact.Status);
        Assert.Null(contact.TypeId);
        Assert.Equal([world.CountryId], contact.CountryIds);
        Assert.Equal([world.Green], contact.TagIds);
        Assert.Equal(r.Partner, contact.PartnerId);

        var campaign = await RequiredRowAsync("Campaigns", r.Campaign);
        Assert.Equal(world.CampaignTypeId, campaign.TypeId);
        Assert.Equal(r.ManagerUserId, campaign.ResponsibleUserId);
        Assert.Equal("Blankets for the highlands", campaign.Body);
        Assert.Empty(campaign.CountryIds);
        Assert.Equal([world.Red], campaign.TagIds);

        var project = await RequiredRowAsync("Projects", r.Project);
        Assert.Equal(r.ProjectCode, project.Code);
        Assert.Equal("High", project.Priority);
        Assert.False(project.IsPaused);
        Assert.Null(project.IsBlocked);
        Assert.Equal(world.ProjectTypeId, project.TypeId);
        Assert.Equal([world.CountryId], project.CountryIds);
        Assert.Equal([world.Blue], project.TagIds);
        Assert.Equal(r.Partner, project.PartnerId);
        Assert.Equal(r.Campaign, project.CampaignId);

        var task = await RequiredRowAsync("Tasks", r.Task);
        Assert.Equal("Urgent", task.Priority);
        Assert.False(task.IsBlocked);
        Assert.Null(task.IsPaused);
        Assert.Equal(T0.AddDays(7), task.DueAt);
        Assert.Equal(r.AssigneeUserId, task.ResponsibleUserId);
        Assert.Equal(world.TaskTypeId, task.TypeId);
        Assert.Equal(r.Project, task.ProjectId);
        Assert.Null(task.PartnerId);
        Assert.Equal("Ring the field office", task.Body);

        var note = await RequiredRowAsync("Notes", r.Note);
        Assert.Equal("The kickoff went well.", note.Title);
        Assert.Equal("The kickoff went well.", note.Body);
        Assert.Null(note.Status);
        Assert.Null(note.TypeId);
        Assert.Equal(r.AuthorUserId, note.ResponsibleUserId);
        Assert.Equal(r.Partner, note.PartnerId);
        Assert.Equal(Sorted(world.Red, world.Blue), note.TagIds);

        var document = await RequiredRowAsync("Documents", r.Document);
        Assert.StartsWith("Report-", document.Title);
        Assert.Equal("Quarterly field report report.pdf", document.Body);
        Assert.Null(document.Status);
        Assert.Equal(world.DocumentTypeId, document.TypeId);
        Assert.Equal(r.UploaderUserId, document.ResponsibleUserId);
        Assert.Equal(r.Campaign, document.CampaignId);
        Assert.Equal(Sorted(world.Red, world.Green), document.TagIds);
    }

    [Fact]
    public async Task Title_update_refreshes_TitleNorm()
    {
        var r = await CreateAllAsync();

        await RunAsync(async context =>
        {
            var partner = await context.Partners.SingleAsync(p => p.Id == r.Partner);
            partner.Rename("Água Potável Partner");

            var contact = await context.Contacts.SingleAsync(c => c.Id == r.Contact);
            contact.Rename("Água Potável Contact");

            var campaign = await context.Campaigns.SingleAsync(c => c.Id == r.Campaign);
            campaign.Rename("Água Potável Campaign");

            var project = await context.Projects.SingleAsync(p => p.Id == r.Project);
            project.SetDetails(
                "Água Potável Project", project.Priority, project.PartnerId, project.CityId, project.Description,
                project.ManagerUserId, project.TargetQty, project.BeneficiaryCount, T1);

            var task = await context.Set<TaskItem>().SingleAsync(t => t.Id == r.Task);
            task.Update(
                "Água Potável Task", task.Description, task.DueAt, task.Priority, task.TaskTypeId,
                task.AssigneeUserId, T1, projectId: task.ProjectId);

            var document = await new DocumentRepository(context).GetVisibleByIdAsync(r.Document, CancellationToken.None);
            document!.UpdateMetadata("Água Potável Document", document.Description, document.DocumentTypeId);
        }, T1);

        foreach (var (type, id, suffix) in new[]
                 {
                     ("Partners", r.Partner, "partner"), ("Contacts", r.Contact, "contact"),
                     ("Campaigns", r.Campaign, "campaign"), ("Projects", r.Project, "project"),
                     ("Tasks", r.Task, "task"), ("Documents", r.Document, "document"),
                 })
        {
            var row = await RequiredRowAsync(type, id);
            Assert.Equal($"agua potavel {suffix}", row.TitleNorm);
            Assert.Equal(T1, row.UpdatedOnUtc);
        }
    }

    [Fact]
    public async Task Tags_only_edit_loading_nothing_else_keeps_the_row_complete_and_moves_UpdatedOnUtc()
    {
        var r = await CreateAllAsync();
        var before = await RequiredRowAsync("Partners", r.Partner);

        await RunAsync(async context =>
        {
            // Handler-style load: the tags and nothing else — no countries, no program areas.
            var partner = await context.Partners.Include(p => p.Tags).SingleAsync(p => p.Id == r.Partner);
            partner.SetTags([world.Green]);
            await new PartnerRepository(context).UpdateAsync(partner);
        }, T1);

        var after = await RequiredRowAsync("Partners", r.Partner);
        Assert.Equal([world.Green], after.TagIds);
        Assert.Equal(before.CountryIds, after.CountryIds);
        Assert.Equal(Sorted(world.CountryId, world.OtherCountryId), after.CountryIds);
        Assert.Equal(before.Title, after.Title);
        Assert.Equal(before.Status, after.Status);
        Assert.Equal(before.TypeId, after.TypeId);
        Assert.Equal(before.Body, after.Body);
        Assert.Equal(T1, after.UpdatedOnUtc);
        Assert.Equal(T0, after.CreatedOnUtc);
    }

    [Fact]
    public async Task Status_only_change_preserves_the_arrays()
    {
        var r = await CreateAllAsync();

        await RunAsync(async context =>
        {
            (await context.Partners.SingleAsync(p => p.Id == r.Partner)).Activate(T1);
            (await context.Contacts.SingleAsync(c => c.Id == r.Contact)).Deactivate(T1);
            (await context.Projects.SingleAsync(p => p.Id == r.Project)).Submit(T1);
            (await context.Set<TaskItem>().SingleAsync(t => t.Id == r.Task)).Start(T1);
            (await context.Campaigns.SingleAsync(c => c.Id == r.Campaign)).Plan(T1);
        }, T1);

        var campaign = await RequiredRowAsync("Campaigns", r.Campaign);
        Assert.Equal("Planned", campaign.Status);
        Assert.Equal([world.Red], campaign.TagIds);
        Assert.Empty(campaign.CountryIds);

        var partner = await RequiredRowAsync("Partners", r.Partner);
        Assert.Equal("Active", partner.Status);
        Assert.Equal(Sorted(world.CountryId, world.OtherCountryId), partner.CountryIds);
        Assert.Equal(Sorted(world.Red, world.Blue), partner.TagIds);

        var contact = await RequiredRowAsync("Contacts", r.Contact);
        Assert.Equal("Inactive", contact.Status);
        Assert.Equal([world.CountryId], contact.CountryIds);
        Assert.Equal([world.Green], contact.TagIds);

        await using var read = CreatePlainContext();
        var project = await RequiredRowAsync("Projects", r.Project);
        var projectStatus = (await read.Projects.AsNoTracking().SingleAsync(p => p.Id == r.Project)).Status.Name;
        Assert.Equal(projectStatus, project.Status);
        Assert.NotEqual("Draft", project.Status);
        Assert.Equal([world.CountryId], project.CountryIds);
        Assert.Equal([world.Blue], project.TagIds);

        var task = await RequiredRowAsync("Tasks", r.Task);
        var taskStatus = (await read.Set<TaskItem>().AsNoTracking().SingleAsync(t => t.Id == r.Task)).Status.Name;
        Assert.Equal(taskStatus, task.Status);
        Assert.Equal([world.Green], task.TagIds);
    }

    [Fact]
    public async Task Partner_operating_countries_edit_updates_CountryIds()
    {
        var r = await CreateAllAsync();

        await RunAsync(async context =>
        {
            var repository = new PartnerRepository(context);
            var partner = await repository.GetWithReferencesAsync(r.Partner, CancellationToken.None);
            partner!.SetCountries([world.OtherCountryId]);
            await repository.UpdateAsync(partner);
        }, T1);

        var row = await RequiredRowAsync("Partners", r.Partner);
        Assert.Equal([world.OtherCountryId], row.CountryIds);
        Assert.Equal(Sorted(world.Red, world.Blue), row.TagIds);
    }

    [Fact]
    public async Task Removing_one_tag_from_a_note_and_a_document_updates_TagIds()
    {
        var r = await CreateAllAsync();

        await RunAsync(async context =>
        {
            // A note has no tag setter; the link row is the only thing that changes, so the key can only come from
            // the link's FK (ClientNoAction mapping).
            var link = await context.Set<NoteTag>()
                .SingleAsync(t => EF.Property<Guid>(t, "NoteId") == r.Note && t.TagId == world.Blue);
            context.Remove(link);

            var document = await new DocumentRepository(context).GetVisibleByIdAsync(r.Document, CancellationToken.None);
            document!.SetTags([world.Red]);
        }, T1);

        Assert.Equal([world.Red], (await RequiredRowAsync("Notes", r.Note)).TagIds);
        Assert.Equal([world.Red], (await RequiredRowAsync("Documents", r.Document)).TagIds);
    }

    [Theory]
    [InlineData(CaptureOrder.CaptureFirst)]
    [InlineData(CaptureOrder.CaptureLast)]
    public async Task Soft_deleted_note_and_document_rows_are_removed(CaptureOrder order)
    {
        var r = await CreateAllAsync(order);
        Assert.NotNull(await RowAsync("Notes", r.Note));
        Assert.NotNull(await RowAsync("Documents", r.Document));

        await RunAsync(async context =>
        {
            context.Remove(await context.Set<Note>().SingleAsync(n => n.Id == r.Note));
            context.Remove(await context.Set<Document>().SingleAsync(d => d.Id == r.Document));
        }, T1, order);

        Assert.Null(await RowAsync("Notes", r.Note));
        Assert.Null(await RowAsync("Documents", r.Document));

        // The interceptor turned both into soft deletes: the source rows survive, flagged.
        await using var read = CreatePlainContext();
        Assert.True(await read.Set<Note>().IgnoreQueryFilters().AnyAsync(n => n.Id == r.Note && n.IsDeleted));
        Assert.True(await read.Set<Document>().IgnoreQueryFilters().AnyAsync(d => d.Id == r.Document && d.IsDeleted));
    }

    [Fact]
    public async Task Write_made_by_a_domain_event_handler_is_captured()
    {
        var r = await CreateAllAsync();
        Assert.Equal(T0, (await RequiredRowAsync("Partners", r.Partner)).UpdatedOnUtc);

        // The command stages only a rating, which is not searchable. The partner is written by the score
        // projection handler during the drain loop — the only way its key can reach the participant.
        await RunAsync(context =>
        {
            context.PartnerAssessmentRatings.Add(PartnerAssessmentRating.Create(
                r.Partner, world.CriterionId, "Communication", 4, null, Guid.NewGuid(), T2));
            return Task.CompletedTask;
        }, T2);

        await using var read = CreatePlainContext();
        Assert.NotNull((await read.Partners.AsNoTracking().SingleAsync(p => p.Id == r.Partner)).AssessmentScore);
        Assert.Equal(T2, (await RequiredRowAsync("Partners", r.Partner)).UpdatedOnUtc);
    }

    [Fact]
    public async Task Rolled_back_command_leaves_the_index_unchanged()
    {
        var r = await CreateAllAsync();
        var before = await RequiredRowAsync("Partners", r.Partner);

        // The projection runs and writes, then a later participant fails: the rollback must take the projection
        // with it.
        await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(async context =>
            {
                (await context.Partners.SingleAsync(p => p.Id == r.Partner)).Rename("Renamed then rolled back");
            },
            T1,
            participants: _ => [new SearchProjectionParticipant(), new ThrowingParticipant()]));

        var after = await RequiredRowAsync("Partners", r.Partner);
        Assert.Equal(before.Title, after.Title);
        Assert.Equal(before.UpdatedOnUtc, after.UpdatedOnUtc);
    }

    [Fact]
    public async Task Commit_with_pending_keys_and_no_participant_throws()
    {
        var partner = NewPartner();

        await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(context =>
            {
                context.Partners.Add(partner);
                return Task.CompletedTask;
            },
            T0,
            participants: _ => []));

        await using var read = CreatePlainContext();
        Assert.False(await read.Partners.AnyAsync(p => p.Id == partner.Id));
        Assert.Null(await RowAsync("Partners", partner.Id));
    }

    [Fact]
    public async Task Contact_phones_are_indexed_in_digits_only_form()
    {
        var contact = ContactAggregate.Create(
            $"Wanjiru-{Guid.NewGuid():N}", T0, EmailAddress.Create("wanjiru@acme.org"),
            PhoneNumber.Create("0712 345 678"));
        contact.SetAdditionalPhones([PhoneNumber.Create("(0722) 000-111")]);
        contact.SetAdditionalEmails([EmailAddress.Create("w.alt@acme.org")]);

        await RunAsync(context =>
        {
            context.Contacts.Add(contact);
            return Task.CompletedTask;
        }, T0);

        var row = await RequiredRowAsync("Contacts", contact.Id);
        Assert.Contains("0712 345 678", row.Body);
        Assert.Contains("0712345678", row.Body);
        Assert.Contains("0722000111", row.Body);
        Assert.Contains("w.alt@acme.org", row.Body);
        Assert.Empty(row.CountryIds);
    }

    [Fact]
    public async Task Note_title_is_the_first_120_characters_whitespace_collapsed()
    {
        var partner = NewPartner();
        var body = "  First   line\n\n second\tline " + string.Concat(Enumerable.Repeat("word ", 60));
        var note = Note.Create(body, Guid.NewGuid(), partnerId: partner.Id);

        await RunAsync(context =>
        {
            context.Partners.Add(partner);
            context.Set<Note>().Add(note);
            return Task.CompletedTask;
        }, T0);

        var expected = Regex.Replace(body.Trim(), @"\s+", " ")[..120];
        var row = await RequiredRowAsync("Notes", note.Id);
        Assert.Equal(expected, row.Title);
        Assert.StartsWith("First line second line word", row.Title);
    }

    public static TheoryData<string> TagsOnlyTypes => ["Contacts", "Campaigns", "Projects", "Tasks"];

    [Theory]
    [MemberData(nameof(TagsOnlyTypes))]
    public async Task Tags_only_edit_per_type_moves_UpdatedOnUtc_and_keeps_the_other_arrays(string type)
    {
        var r = await CreateAllAsync();
        var id = type switch
        {
            "Contacts" => r.Contact,
            "Campaigns" => r.Campaign,
            "Projects" => r.Project,
            _ => r.Task,
        };
        var before = await RequiredRowAsync(type, id);

        await RunAsync(async context =>
        {
            // Handler-style: the tags and nothing else, then the repository's UpdateAsync (DbSet.Update).
            switch (type)
            {
                case "Contacts":
                    var contact = await context.Contacts.Include(c => c.Tags).SingleAsync(c => c.Id == id);
                    contact.SetTags([world.Blue]);
                    await new ContactRepository(context).UpdateAsync(contact);
                    break;
                case "Campaigns":
                    var campaign = await context.Campaigns.Include(c => c.Tags).SingleAsync(c => c.Id == id);
                    campaign.SetTags([world.Blue]);
                    await new CampaignRepository(context).UpdateAsync(campaign);
                    break;
                case "Projects":
                    var project = await context.Projects.Include(p => p.Tags).SingleAsync(p => p.Id == id);
                    project.SetTags([world.Blue, world.Green]);
                    await new ProjectRepository(context).UpdateAsync(project);
                    break;
                default:
                    var task = await context.Set<TaskItem>().Include(t => t.Tags).SingleAsync(t => t.Id == id);
                    task.SetTags([world.Blue]);
                    await new TaskRepository(context).UpdateAsync(task);
                    break;
            }
        }, T1);

        var after = await RequiredRowAsync(type, id);
        Assert.Equal(type == "Projects" ? Sorted(world.Blue, world.Green) : [world.Blue], after.TagIds);
        Assert.NotEqual(before.TagIds, after.TagIds);
        Assert.Equal(before.CountryIds, after.CountryIds);
        Assert.Equal(before.Title, after.Title);
        Assert.Equal(before.Status, after.Status);
        Assert.Equal(before.Body, after.Body);
        Assert.Equal(before.PartnerId, after.PartnerId);
        Assert.Equal(before.CampaignId, after.CampaignId);
        Assert.Equal(before.ProjectId, after.ProjectId);
        Assert.Equal(T0, before.UpdatedOnUtc);
        Assert.Equal(T1, after.UpdatedOnUtc);
    }

    [Fact]
    public async Task Contact_body_is_capped_at_4000_characters()
    {
        var contact = ContactAggregate.Create(
            $"Long-{Guid.NewGuid():N}", T0, EmailAddress.Create("long@acme.org"), PhoneNumber.Create("0700 000 000"));
        contact.SetAdditionalEmails(Enumerable.Range(0, 40)
            .Select(i => EmailAddress.Create($"{new string('a', 120)}{i:00}@acme.org")));

        await RunAsync(context =>
        {
            context.Contacts.Add(contact);
            return Task.CompletedTask;
        }, T0);

        var row = await RequiredRowAsync("Contacts", contact.Id);
        Assert.Equal(4000, row.Body!.Length);
        Assert.StartsWith("long@acme.org", row.Body);
    }

    [Fact]
    public async Task Contact_whatsapp_is_indexed_in_digits_only_form()
    {
        var contact = ContactAggregate.Create(
            $"Otieno-{Guid.NewGuid():N}", T0, EmailAddress.Create("otieno@acme.org"),
            PhoneNumber.Create("0700 000 000"));
        contact.SetChannels(
            EmailAddress.Create("otieno@acme.org"), PhoneNumber.Create("0700 000 000"),
            PhoneNumber.Create("0733 111 222"), null, null);

        await RunAsync(context =>
        {
            context.Contacts.Add(contact);
            return Task.CompletedTask;
        }, T0);

        var row = await RequiredRowAsync("Contacts", contact.Id);
        Assert.Contains("0733 111 222", row.Body);
        Assert.Contains("0733111222", row.Body);
    }

    [Fact]
    public async Task Hard_deleted_source_removes_the_row()
    {
        var campaign = Campaign.Create(
            $"Gone-{Guid.NewGuid():N}", T0, world.CampaignTypeId, CampaignPeriod.Create(T0, T0.AddMonths(1)));

        await RunAsync(context =>
        {
            context.Campaigns.Add(campaign);
            return Task.CompletedTask;
        }, T0);
        Assert.NotNull(await RowAsync("Campaigns", campaign.Id));

        await RunAsync(async context =>
            context.Campaigns.Remove(await context.Campaigns.SingleAsync(c => c.Id == campaign.Id)), T1);

        await using var read = CreatePlainContext();
        Assert.False(await read.Campaigns.IgnoreQueryFilters().AnyAsync(c => c.Id == campaign.Id));
        Assert.Null(await RowAsync("Campaigns", campaign.Id));
    }

    [Fact]
    public async Task ProjectAsync_without_a_transaction_throws_before_writing()
    {
        var r = await CreateAllAsync();
        var key = new SearchKey(Talim.Erp.Srm.Application.Common.SrmModule.Partners, r.Partner);

        await using (var context = CreatePlainContext())
        {
            await context.SearchDocuments.Where(d => d.EntityId == r.Partner).ExecuteDeleteAsync();

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                SearchProjector.ProjectAsync(context.Database, [key], CancellationToken.None));
        }

        Assert.Null(await RowAsync("Partners", r.Partner));
    }

    // ── Doubles ──────────────────────────────────────────────────────────────────

    private sealed class ThrowingParticipant : IPreCommitParticipant
    {
        public ValueTask BeforeCommitAsync(DbContext context, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("boom after projection");
    }
}
