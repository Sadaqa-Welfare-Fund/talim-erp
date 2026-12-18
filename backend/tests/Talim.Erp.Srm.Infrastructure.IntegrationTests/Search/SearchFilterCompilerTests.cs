using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;
using Talim.Erp.Srm.Application.Common.Search.Filters;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Search;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests.Search;

/// <summary>
/// The filter tree compiled to SQL over real Postgres 16 (spec §4.2 truth table, §4.3, §4.5): the complement rule
/// on non-applicable types, scalar/array/boolean/date semantics, <c>me</c>, qualified statuses, all/any with a group,
/// ancestry expansion over the live source tables (including a re-parent with no re-projection), overdue, the SQL
/// shape (<c>&amp;&amp;</c>, <c>@&gt;</c>, <c>IN (SELECT</c>), the canvas example through the repository, and the GIN
/// index plan. <c>SearchDocuments</c> is emptied before every test, so each test owns the whole index.
/// </summary>
public sealed class SearchFilterCompilerTests(SearchCaptureFixture world)
    : IClassFixture<SearchCaptureFixture>, IAsyncLifetime
{
    private static readonly DateTimeOffset T0 = SearchTestHarness.T0;
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly SearchTestHarness _harness = new(world);

    public async Task InitializeAsync()
    {
        await using var context = _harness.CreatePlainContext();
        await context.Database.ExecuteSqlRawAsync("TRUNCATE \"SearchDocuments\"");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // ── Tree builders ──

    private static SearchFilter All(params SearchCondition[] conditions) => new(SearchMatch.All, conditions);

    private static SearchFilter Any(params SearchCondition[] conditions) => new(SearchMatch.Any, conditions);

    private static SearchFieldCondition Cond(SearchField field, SearchOperator op, params SearchValue[] values) =>
        new(field, op, values);

    private static SearchGroupCondition Group(SearchFilter filter) => new(filter);

    private static SearchIdValue Id(Guid id) => new(id);

    private static SearchBooleanValue Flag(bool value) => new(value);

    private static SearchDateValue Day(int month, int day) => new(new DateOnly(2026, month, day));

    private static SearchStatusValue Status(string name, SrmModule? type = null) => new(type, name);

    private static SearchPriorityValue Priority(string name) => new(name);

    private static readonly SearchMeValue Me = SearchMeValue.Instance;

    // ── Seeding ──

    private sealed record Doc(SrmModule Type)
    {
        public Guid Id { get; init; } = Guid.NewGuid();
        public string Title { get; init; } = "Row";
        public string? Status { get; init; }
        public Guid? TypeId { get; init; }
        public string? Priority { get; init; }
        public bool? IsPaused { get; init; }
        public bool? IsBlocked { get; init; }
        public DateTimeOffset? DueAt { get; init; }
        public Guid? Responsible { get; init; }
        public Guid[] Countries { get; init; } = [];
        public Guid[] Tags { get; init; } = [];
        public Guid? PartnerId { get; init; }
        public DateTimeOffset Created { get; init; } = T0;
        public DateTimeOffset Updated { get; init; } = T0;
    }

    private async Task<Guid> InsertAsync(Doc doc)
    {
        await InsertAsync([doc]);
        return doc.Id;
    }

    private async Task InsertAsync(IEnumerable<Doc> docs)
    {
        await using var context = _harness.CreatePlainContext();
        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();
        foreach (var doc in docs)
        {
            await using var command = connection.CreateCommand();
            command.CommandText =
                """
                INSERT INTO "SearchDocuments"
                    ("EntityType", "EntityId", "Title", "Status", "TypeId", "Priority", "IsPaused", "IsBlocked",
                     "DueAt", "ResponsibleUserId", "CountryIds", "TagIds", "PartnerId", "CreatedOnUtc", "UpdatedOnUtc")
                VALUES (@type, @id, @title, @status, @typeId, @priority, @paused, @blocked,
                        @due, @responsible, @countries, @tags, @partner, @created, @updated)
                """;
            Add(command, "type", doc.Type.Name);
            Add(command, "id", doc.Id);
            Add(command, "title", doc.Title);
            Add(command, "status", doc.Status);
            Add(command, "typeId", doc.TypeId);
            Add(command, "priority", doc.Priority);
            Add(command, "paused", doc.IsPaused);
            Add(command, "blocked", doc.IsBlocked);
            Add(command, "due", doc.DueAt);
            Add(command, "responsible", doc.Responsible);
            Add(command, "countries", doc.Countries);
            Add(command, "tags", doc.Tags);
            Add(command, "partner", doc.PartnerId);
            Add(command, "created", doc.Created);
            Add(command, "updated", doc.Updated);
            await command.ExecuteNonQueryAsync();
        }
    }

    private static void Add(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }

    private async Task<HashSet<Guid>> MatchAsync(SearchFilter filter, Guid? me = null)
    {
        await using var context = _harness.CreatePlainContext();
        var predicate = SearchFilterCompiler.Compile(filter, context, me, Now);
        return (await context.SearchDocuments.AsNoTracking().Where(predicate).Select(d => d.EntityId).ToListAsync())
            .ToHashSet();
    }

    private Task<HashSet<Guid>> MatchAsync(SearchCondition condition, Guid? me = null) =>
        MatchAsync(All(condition), me);

    private static void AssertSet(IEnumerable<Guid> expected, IEnumerable<Guid> actual) =>
        Assert.Equal(expected.OrderBy(g => g), actual.OrderBy(g => g));

    // ── Complement rule ──

    [Fact]
    public async Task Positive_operator_is_false_on_a_non_applicable_type_whatever_its_column_holds()
    {
        var kenya = world.CountryId;
        var partner = await InsertAsync(new Doc(SrmModule.Partners) { Countries = [kenya], Status = "Active" });
        // Column values a non-applicable type never carries — applicability is by EntityType, not by column.
        await InsertAsync(new Doc(SrmModule.Campaigns) { Countries = [kenya] });
        await InsertAsync(new Doc(SrmModule.Notes) { Status = "Active" });
        await InsertAsync(new Doc(SrmModule.Partners) { IsPaused = true });

        AssertSet([partner], await MatchAsync(Cond(SearchField.Country, SearchOperator.In, Id(kenya))));
        AssertSet([partner], await MatchAsync(Cond(SearchField.Status, SearchOperator.In, Status("Active"))));
        Assert.Empty(await MatchAsync(Cond(SearchField.Paused, SearchOperator.Is, Flag(true))));
    }

    [Fact]
    public async Task Negative_operator_is_true_on_a_non_applicable_type()
    {
        var active = await InsertAsync(new Doc(SrmModule.Partners) { Status = "Active" });
        await InsertAsync(new Doc(SrmModule.Partners) { Status = "Archived" });
        var note = await InsertAsync(new Doc(SrmModule.Notes));
        var document = await InsertAsync(new Doc(SrmModule.Documents));
        var oddNote = await InsertAsync(new Doc(SrmModule.Notes) { Status = "Archived" });

        AssertSet(
            [active, note, document, oddNote],
            await MatchAsync(Cond(SearchField.Status, SearchOperator.NotIn, Status("Archived"))));
    }

    [Fact]
    public async Task Is_empty_keeps_non_applicable_types_and_is_not_empty_drops_them()
    {
        var user = Guid.NewGuid();
        var partner = await InsertAsync(new Doc(SrmModule.Partners) { Responsible = user });
        var contact = await InsertAsync(new Doc(SrmModule.Contacts));
        var assigned = await InsertAsync(new Doc(SrmModule.Tasks) { Responsible = user });
        var unassigned = await InsertAsync(new Doc(SrmModule.Tasks));

        AssertSet(
            [partner, contact, unassigned],
            await MatchAsync(Cond(SearchField.Responsible, SearchOperator.IsEmpty)));
        AssertSet([assigned], await MatchAsync(Cond(SearchField.Responsible, SearchOperator.IsNotEmpty)));
    }

    [Fact]
    public async Task Array_not_in_is_the_exact_complement_including_non_applicable_and_empty_arrays()
    {
        var kenya = world.CountryId;
        var oddCampaign = await InsertAsync(new Doc(SrmModule.Campaigns) { Countries = [kenya] });
        await InsertAsync(new Doc(SrmModule.Partners) { Countries = [kenya, world.OtherCountryId] });
        var empty = await InsertAsync(new Doc(SrmModule.Partners));
        var elsewhere = await InsertAsync(new Doc(SrmModule.Projects) { Countries = [world.OtherCountryId] });

        AssertSet(
            [oddCampaign, empty, elsewhere],
            await MatchAsync(Cond(SearchField.Country, SearchOperator.NotIn, Id(kenya))));
    }

    // ── Scalars ──

    [Fact]
    public async Task Scalar_in_matches_only_non_null_listed_values_and_several_values_mean_any()
    {
        var (u, other, third) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var mine = await InsertAsync(new Doc(SrmModule.Tasks) { Responsible = u });
        var theirs = await InsertAsync(new Doc(SrmModule.Tasks) { Responsible = other });
        await InsertAsync(new Doc(SrmModule.Tasks) { Responsible = third });
        await InsertAsync(new Doc(SrmModule.Tasks));

        AssertSet([mine], await MatchAsync(Cond(SearchField.Responsible, SearchOperator.In, Id(u))));
        AssertSet([mine, theirs], await MatchAsync(Cond(SearchField.Responsible, SearchOperator.In, Id(u), Id(other))));
    }

    [Fact]
    public async Task Scalar_not_in_keeps_a_null_column()
    {
        var u = Guid.NewGuid();
        await InsertAsync(new Doc(SrmModule.Tasks) { Responsible = u });
        var theirs = await InsertAsync(new Doc(SrmModule.Tasks) { Responsible = Guid.NewGuid() });
        var nobody = await InsertAsync(new Doc(SrmModule.Tasks));
        var partner = await InsertAsync(new Doc(SrmModule.Partners));

        AssertSet(
            [theirs, nobody, partner],
            await MatchAsync(Cond(SearchField.Responsible, SearchOperator.NotIn, Id(u))));

        var high = await InsertAsync(new Doc(SrmModule.Projects) { Priority = "High" });
        var noPriority = await InsertAsync(new Doc(SrmModule.Projects));
        Assert.DoesNotContain(high, await MatchAsync(Cond(SearchField.Priority, SearchOperator.NotIn, Priority("High"))));
        Assert.Contains(noPriority, await MatchAsync(Cond(SearchField.Priority, SearchOperator.NotIn, Priority("High"))));
    }

    [Fact]
    public async Task Priority_and_record_type_follow_their_applicability()
    {
        var type = Guid.NewGuid();
        var high = await InsertAsync(new Doc(SrmModule.Projects) { Priority = "High", TypeId = type });
        var urgent = await InsertAsync(new Doc(SrmModule.Tasks) { Priority = "Urgent" });
        await InsertAsync(new Doc(SrmModule.Tasks) { Priority = "Low" });
        var contact = await InsertAsync(new Doc(SrmModule.Contacts) { TypeId = type });

        AssertSet(
            [high, urgent],
            await MatchAsync(Cond(SearchField.Priority, SearchOperator.In, Priority("High"), Priority("Urgent"))));
        AssertSet([high], await MatchAsync(Cond(SearchField.RecordType, SearchOperator.In, Id(type))));
        Assert.Contains(contact, await MatchAsync(Cond(SearchField.RecordType, SearchOperator.NotIn, Id(type))));
    }

    // ── Arrays ──

    [Fact]
    public async Task Tag_in_all_and_not_in()
    {
        var (red, blue, green) = (world.Red, world.Blue, world.Green);
        var partner = await InsertAsync(new Doc(SrmModule.Partners) { Tags = [red, blue] });
        var campaign = await InsertAsync(new Doc(SrmModule.Campaigns) { Tags = [red] });
        var note = await InsertAsync(new Doc(SrmModule.Notes));
        var document = await InsertAsync(new Doc(SrmModule.Documents) { Tags = [blue, green] });

        AssertSet(
            [partner, campaign, document],
            await MatchAsync(Cond(SearchField.Tag, SearchOperator.In, Id(red), Id(green))));
        AssertSet([partner], await MatchAsync(Cond(SearchField.Tag, SearchOperator.All, Id(red), Id(blue))));
        AssertSet([note, document], await MatchAsync(Cond(SearchField.Tag, SearchOperator.NotIn, Id(red))));
    }

    // ── Booleans ──

    [Fact]
    public async Task Boolean_is_true_and_is_false_on_applicable_rows_and_is_false_keeps_the_rest()
    {
        var blocked = await InsertAsync(new Doc(SrmModule.Tasks) { IsBlocked = true });
        var free = await InsertAsync(new Doc(SrmModule.Tasks) { IsBlocked = false });
        var paused = await InsertAsync(new Doc(SrmModule.Projects) { IsPaused = true });
        var running = await InsertAsync(new Doc(SrmModule.Projects) { IsPaused = false });
        var partner = await InsertAsync(new Doc(SrmModule.Partners));

        AssertSet([blocked], await MatchAsync(Cond(SearchField.Blocked, SearchOperator.Is, Flag(true))));
        AssertSet(
            [free, paused, running, partner],
            await MatchAsync(Cond(SearchField.Blocked, SearchOperator.Is, Flag(false))));
        AssertSet([paused], await MatchAsync(Cond(SearchField.Paused, SearchOperator.Is, Flag(true))));
        AssertSet(
            [blocked, free, running, partner],
            await MatchAsync(Cond(SearchField.Paused, SearchOperator.Is, Flag(false))));
    }

    // ── me ──

    [Fact]
    public async Task Me_without_a_local_user_is_removed_and_an_emptied_list_is_false_or_true()
    {
        var (me, other) = (Guid.NewGuid(), Guid.NewGuid());
        var mine = await InsertAsync(new Doc(SrmModule.Tasks) { Responsible = me });
        var theirs = await InsertAsync(new Doc(SrmModule.Tasks) { Responsible = other });
        var nobody = await InsertAsync(new Doc(SrmModule.Tasks));
        var partner = await InsertAsync(new Doc(SrmModule.Partners));

        Assert.Empty(await MatchAsync(Cond(SearchField.Responsible, SearchOperator.In, Me)));
        AssertSet([theirs], await MatchAsync(Cond(SearchField.Responsible, SearchOperator.In, Me, Id(other))));
        AssertSet(
            [mine, theirs, nobody, partner],
            await MatchAsync(Cond(SearchField.Responsible, SearchOperator.NotIn, Me)));

        AssertSet([mine], await MatchAsync(Cond(SearchField.Responsible, SearchOperator.In, Me), me));
        AssertSet(
            [theirs, nobody, partner],
            await MatchAsync(Cond(SearchField.Responsible, SearchOperator.NotIn, Me), me));
    }

    // ── Status ──

    [Fact]
    public async Task Qualified_status_narrows_to_its_type_and_unqualified_is_the_union()
    {
        var project = await InsertAsync(new Doc(SrmModule.Projects) { Status = "InProgress" });
        var task = await InsertAsync(new Doc(SrmModule.Tasks) { Status = "InProgress" });
        var partner = await InsertAsync(new Doc(SrmModule.Partners) { Status = "Active" });
        var draft = await InsertAsync(new Doc(SrmModule.Projects) { Status = "Draft" });

        AssertSet(
            [project],
            await MatchAsync(Cond(SearchField.Status, SearchOperator.In, Status("InProgress", SrmModule.Projects))));
        AssertSet([project, task], await MatchAsync(Cond(SearchField.Status, SearchOperator.In, Status("InProgress"))));
        AssertSet(
            [task, partner, draft],
            await MatchAsync(Cond(SearchField.Status, SearchOperator.NotIn, Status("InProgress", SrmModule.Projects))));
        AssertSet(
            [partner, draft],
            await MatchAsync(Cond(SearchField.Status, SearchOperator.In, Status("Active"), Status("Draft"))));
    }

    // ── all / any / group ──

    [Fact]
    public async Task All_any_and_a_group_inside_all()
    {
        var (red, kenya, u) = (world.Red, world.CountryId, Guid.NewGuid());
        var redKenya = await InsertAsync(new Doc(SrmModule.Partners) { Tags = [red], Countries = [kenya] });
        var redMine = await InsertAsync(new Doc(SrmModule.Tasks) { Tags = [red], Responsible = u });
        var redNeither = await InsertAsync(new Doc(SrmModule.Projects) { Tags = [red] });
        var kenyaOnly = await InsertAsync(new Doc(SrmModule.Projects) { Countries = [kenya] });

        var group = Group(Any(
            Cond(SearchField.Country, SearchOperator.In, Id(kenya)),
            Cond(SearchField.Responsible, SearchOperator.In, Id(u))));

        AssertSet(
            [redKenya, redMine],
            await MatchAsync(All(Cond(SearchField.Tag, SearchOperator.In, Id(red)), group)));
        AssertSet(
            [redKenya, redMine, redNeither, kenyaOnly],
            await MatchAsync(Any(Cond(SearchField.Tag, SearchOperator.In, Id(red)), group)));
        AssertSet(
            [redKenya],
            await MatchAsync(All(
                Cond(SearchField.Tag, SearchOperator.In, Id(red)),
                Cond(SearchField.Country, SearchOperator.In, Id(kenya)))));
    }

    // ── Ancestry ──

    [Fact]
    public async Task Partner_in_finds_a_note_on_a_task_on_a_project_of_the_partner_and_follows_a_reparent()
    {
        var seed = await _harness.CreateAllAsync();
        var other = _harness.NewPartner();
        var taskNote = Note.Create("Note on the task.", Guid.NewGuid(), taskId: seed.Task);
        var contactNote = Note.Create("Note on the contact.", Guid.NewGuid(), contactId: seed.Contact);
        var partnerTask = NewTask(partnerId: seed.Partner);
        var contactTask = NewTask(contactId: seed.Contact);
        var contactTaskNote = Note.Create("Note on the contact's task.", Guid.NewGuid(), taskId: contactTask.Id);
        await _harness.RunAsync(
            context =>
            {
                context.Partners.Add(other);
                context.Tasks.AddRange(partnerTask, contactTask);
                context.Notes.AddRange(taskNote, contactNote, contactTaskNote);
                return Task.CompletedTask;
            },
            T0);

        AssertSet(
            [
                seed.Contact, seed.Project, seed.Task, seed.Note, taskNote.Id, contactNote.Id,
                partnerTask.Id, contactTask.Id, contactTaskNote.Id,
            ],
            await MatchAsync(Cond(SearchField.Partner, SearchOperator.In, Id(seed.Partner))));
        var notUnder = await MatchAsync(Cond(SearchField.Partner, SearchOperator.NotIn, Id(seed.Partner)));
        Assert.Contains(seed.Partner, notUnder);
        Assert.Contains(seed.Campaign, notUnder);
        Assert.Contains(seed.Document, notUnder);
        Assert.DoesNotContain(taskNote.Id, notUnder);

        // Re-parent the project in the source only: the index is not touched.
        await using (var context = _harness.CreatePlainContext())
        {
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE \"Projects\" SET \"PartnerId\" = {other.Id} WHERE \"Id\" = {seed.Project}");
        }

        var underNew = await MatchAsync(Cond(SearchField.Partner, SearchOperator.In, Id(other.Id)));
        var underOld = await MatchAsync(Cond(SearchField.Partner, SearchOperator.In, Id(seed.Partner)));
        Assert.Contains(taskNote.Id, underNew);
        Assert.Contains(seed.Task, underNew);
        Assert.DoesNotContain(taskNote.Id, underOld);
        Assert.DoesNotContain(seed.Task, underOld);
        Assert.Contains(contactNote.Id, underOld);
    }

    [Fact]
    public async Task Campaign_and_project_in_expand_through_projects_and_tasks()
    {
        var seed = await _harness.CreateAllAsync();
        var taskNote = Note.Create("Note on the task.", Guid.NewGuid(), taskId: seed.Task);
        var campaignTask = NewTask(campaignId: seed.Campaign);
        var campaignTaskNote = Note.Create("Note on the campaign's task.", Guid.NewGuid(), taskId: campaignTask.Id);
        await _harness.RunAsync(
            context =>
            {
                context.Tasks.Add(campaignTask);
                context.Notes.AddRange(taskNote, campaignTaskNote);
                return Task.CompletedTask;
            },
            T0);

        AssertSet(
            [seed.Project, seed.Task, seed.Document, taskNote.Id, campaignTask.Id, campaignTaskNote.Id],
            await MatchAsync(Cond(SearchField.Campaign, SearchOperator.In, Id(seed.Campaign))));
        AssertSet(
            [seed.Task, taskNote.Id],
            await MatchAsync(Cond(SearchField.Project, SearchOperator.In, Id(seed.Project))));
        var notInProject = await MatchAsync(Cond(SearchField.Project, SearchOperator.NotIn, Id(seed.Project)));
        Assert.Contains(seed.Project, notInProject);
        Assert.Contains(seed.Note, notInProject);
        Assert.DoesNotContain(taskNote.Id, notInProject);
    }

    private TaskItem NewTask(
        Guid? partnerId = null, Guid? campaignId = null, Guid? projectId = null, Guid? contactId = null,
        DateTimeOffset? due = null) =>
        TaskItem.Create(
            $"Task-{Guid.NewGuid():N}", due ?? T0.AddDays(7), T0, world.TaskTypeId, Guid.NewGuid(),
            TaskItemPriority.Medium, partnerId: partnerId, campaignId: campaignId, projectId: projectId,
            contactId: contactId);

    // ── Overdue ──

    [Fact]
    public async Task Overdue_matches_the_task_aggregates_overdue_rule_for_every_status()
    {
        var partner = _harness.NewPartner();
        var tasks = new List<TaskItem>();
        foreach (var due in new[] { Now.AddDays(-2), Now.AddMinutes(-1), Now.AddMinutes(1), Now.AddDays(2) })
        {
            var pending = NewTask(partnerId: partner.Id, due: due);
            var started = NewTask(partnerId: partner.Id, due: due);
            started.Start(T0);
            var completed = NewTask(partnerId: partner.Id, due: due);
            completed.Start(T0);
            completed.Complete(T0);
            var cancelled = NewTask(partnerId: partner.Id, due: due);
            cancelled.Cancel(null, "no longer needed", T0);
            tasks.AddRange([pending, started, completed, cancelled]);
        }

        Assert.Equal(
            TaskItemStatus.List.Select(s => s.Name).Order(),
            tasks.Select(t => t.Status.Name).Distinct().Order());
        await _harness.RunAsync(
            context =>
            {
                context.Partners.Add(partner);
                context.Tasks.AddRange(tasks);
                return Task.CompletedTask;
            },
            T0);

        var ids = tasks.Select(t => t.Id).ToList();
        await using var context = _harness.CreatePlainContext();
        var byAggregate = await context.Tasks.AsNoTracking()
            .Where(t => ids.Contains(t.Id))
            .Where(TaskItem.OverdueAsOf(Now))
            .Select(t => t.Id)
            .ToListAsync();
        var bySearch = await context.SearchDocuments.AsNoTracking()
            .Where(d => ids.Contains(d.EntityId))
            .Where(SearchFilterCompiler.Compile(
                All(Cond(SearchField.Overdue, SearchOperator.Is, Flag(true))), context, null, Now))
            .Select(d => d.EntityId)
            .ToListAsync();

        Assert.Equal(4, byAggregate.Count);
        AssertSet(byAggregate, bySearch);
    }

    [Fact]
    public async Task Overdue_is_due_before_now_and_not_completed_or_cancelled()
    {
        var late = await InsertAsync(new Doc(SrmModule.Tasks) { DueAt = Now.AddHours(-1), Status = "InProgress" });
        var latePending = await InsertAsync(new Doc(SrmModule.Tasks) { DueAt = Now.AddDays(-3), Status = "Pending" });
        var done = await InsertAsync(new Doc(SrmModule.Tasks) { DueAt = Now.AddHours(-1), Status = "Completed" });
        var dropped = await InsertAsync(new Doc(SrmModule.Tasks) { DueAt = Now.AddHours(-1), Status = "Cancelled" });
        var upcoming = await InsertAsync(new Doc(SrmModule.Tasks) { DueAt = Now.AddHours(1), Status = "Pending" });
        var undated = await InsertAsync(new Doc(SrmModule.Tasks) { Status = "Pending" });
        var partner = await InsertAsync(new Doc(SrmModule.Partners) { Status = "Active" });

        AssertSet([late, latePending], await MatchAsync(Cond(SearchField.Overdue, SearchOperator.Is, Flag(true))));
        AssertSet(
            [done, dropped, upcoming, undated, partner],
            await MatchAsync(Cond(SearchField.Overdue, SearchOperator.Is, Flag(false))));
    }

    // ── Dates ──

    [Fact]
    public async Task Due_before_and_after_exclude_the_day_and_between_includes_both_days()
    {
        DateTimeOffset At(int day, int hour, int minute = 0) => new(2026, 6, day, hour, minute, 0, TimeSpan.Zero);
        var ninthLate = await InsertAsync(new Doc(SrmModule.Tasks) { DueAt = At(9, 23, 59) });
        var tenthStart = await InsertAsync(new Doc(SrmModule.Tasks) { DueAt = At(10, 0) });
        var tenthLate = await InsertAsync(new Doc(SrmModule.Tasks) { DueAt = At(10, 23, 59) });
        var eleventh = await InsertAsync(new Doc(SrmModule.Tasks) { DueAt = At(11, 0) });
        var twelfth = await InsertAsync(new Doc(SrmModule.Tasks) { DueAt = At(12, 0) });
        await InsertAsync(new Doc(SrmModule.Tasks));
        await InsertAsync(new Doc(SrmModule.Partners));

        AssertSet([ninthLate], await MatchAsync(Cond(SearchField.Due, SearchOperator.Before, Day(6, 10))));
        AssertSet([eleventh, twelfth], await MatchAsync(Cond(SearchField.Due, SearchOperator.After, Day(6, 10))));
        AssertSet(
            [tenthStart, tenthLate, eleventh],
            await MatchAsync(Cond(SearchField.Due, SearchOperator.Between, Day(6, 10), Day(6, 11))));
    }

    [Fact]
    public async Task Updated_and_created_use_day_windows_on_every_type()
    {
        var before = await InsertAsync(new Doc(SrmModule.Notes)
        {
            Created = new(2026, 5, 31, 23, 0, 0, TimeSpan.Zero), Updated = new(2026, 5, 31, 23, 0, 0, TimeSpan.Zero),
        });
        var on = await InsertAsync(new Doc(SrmModule.Partners)
        {
            Created = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero), Updated = new(2026, 6, 1, 18, 0, 0, TimeSpan.Zero),
        });
        var after = await InsertAsync(new Doc(SrmModule.Documents)
        {
            Created = new(2026, 6, 2, 0, 0, 0, TimeSpan.Zero), Updated = new(2026, 6, 2, 0, 0, 0, TimeSpan.Zero),
        });

        AssertSet([before], await MatchAsync(Cond(SearchField.Updated, SearchOperator.Before, Day(6, 1))));
        AssertSet([after], await MatchAsync(Cond(SearchField.Updated, SearchOperator.After, Day(6, 1))));
        AssertSet([on], await MatchAsync(Cond(SearchField.Updated, SearchOperator.Between, Day(6, 1), Day(6, 1))));
        AssertSet([on, after], await MatchAsync(Cond(SearchField.Created, SearchOperator.Between, Day(6, 1), Day(6, 2))));
    }

    // ── SQL shape ──

    [Fact]
    public async Task Arrays_compile_to_overlap_and_contains_and_ancestry_to_in_subqueries()
    {
        await using var context = _harness.CreatePlainContext();
        string Sql(SearchCondition condition) => context.SearchDocuments
            .Where(SearchFilterCompiler.Compile(All(condition), context, null, Now)).ToQueryString();

        Assert.Contains("\"TagIds\" && ", Sql(Cond(SearchField.Tag, SearchOperator.In, Id(world.Red))));
        var all = Sql(Cond(SearchField.Tag, SearchOperator.All, Id(world.Red), Id(world.Blue)));
        Assert.True(
            all.Contains("\"TagIds\" @> ", StringComparison.Ordinal)
                || all.Contains("<@ s.\"TagIds\"", StringComparison.Ordinal),
            all);
        Assert.Contains("\"CountryIds\" && ", Sql(Cond(SearchField.Country, SearchOperator.In, Id(world.CountryId))));

        var partner = Sql(Cond(SearchField.Partner, SearchOperator.In, Id(Guid.NewGuid())));
        Assert.Contains("\"ProjectId\" IN (", partner);
        Assert.Contains("\"ContactId\" IN (", partner);
        Assert.Contains("\"TaskId\" IN (", partner);
        Assert.Contains("FROM \"Projects\"", partner);
        Assert.Contains("FROM \"Contacts\"", partner);
        Assert.Contains("FROM \"Tasks\"", partner);
        await Task.CompletedTask;
    }

    // ── Through the repository ──

    [Fact]
    public async Task Canvas_example_returns_exactly_the_expected_rows_and_the_type_facet_sees_the_filter()
    {
        var (wash, kenya, uganda, me) = (world.Green, world.CountryId, world.OtherCountryId, Guid.NewGuid());
        var partnerKenya = await InsertAsync(new Doc(SrmModule.Partners) { Status = "Active", Tags = [wash], Countries = [kenya] });
        var projectMine = await InsertAsync(new Doc(SrmModule.Projects) { Status = "Draft", Tags = [wash], Countries = [uganda], Responsible = me });
        var projectKenya = await InsertAsync(new Doc(SrmModule.Projects) { Status = "Active", Tags = [wash], Countries = [kenya] });
        await InsertAsync(new Doc(SrmModule.Partners) { Status = "Archived", Tags = [wash], Countries = [kenya] });
        await InsertAsync(new Doc(SrmModule.Partners) { Status = "Active", Countries = [kenya] });
        await InsertAsync(new Doc(SrmModule.Partners) { Status = "Active", Tags = [wash], Countries = [uganda] });
        await InsertAsync(new Doc(SrmModule.Projects) { Status = "InProgress", Tags = [wash], Countries = [kenya] });
        await InsertAsync(new Doc(SrmModule.Campaigns) { Status = "Active", Tags = [wash], Responsible = me });

        var filter = All(
            Cond(SearchField.Status, SearchOperator.In, Status("Active"), Status("Draft")),
            Cond(SearchField.Tag, SearchOperator.In, Id(wash)),
            Group(Any(
                Cond(SearchField.Country, SearchOperator.In, Id(kenya)),
                Cond(SearchField.Responsible, SearchOperator.In, Me))));
        var criteria = new SearchCriteria(
            null, [], SrmModule.List.ToList(), [SrmModule.Partners, SrmModule.Projects], SearchSort.Updated,
            filter, me, Now);

        await using var context = _harness.CreatePlainContext();
        var page = await new SearchReadRepository(context).SearchAsync(criteria, 1, 20, CancellationToken.None);

        AssertSet([partnerKenya, projectMine, projectKenya], page.Rows.Select(r => r.EntityId));
        Assert.Equal(1, page.TypeCounts[SrmModule.Partners]);
        Assert.Equal(2, page.TypeCounts[SrmModule.Projects]);
        Assert.Equal(1, page.TypeCounts[SrmModule.Campaigns]);
        Assert.Equal(3, page.TypeCounts.Count);
    }

    [Fact]
    public async Task A_filter_without_a_clock_reading_is_rejected()
    {
        var criteria = new SearchCriteria(
            null, [], SrmModule.List.ToList(), null, SearchSort.Updated,
            All(Cond(SearchField.Overdue, SearchOperator.Is, Flag(true))));

        await using var context = _harness.CreatePlainContext();
        await Assert.ThrowsAsync<ArgumentException>(() =>
            new SearchReadRepository(context).SearchAsync(criteria, 1, 20, CancellationToken.None));
    }

    // ── Index usage ──

    [Fact]
    public async Task Tag_and_country_in_use_their_gin_indexes_on_ten_thousand_rows()
    {
        var rare = Guid.NewGuid();
        var rareCountry = Guid.NewGuid();
        await using (var seed = _harness.CreatePlainContext())
        {
            // 10 000 rows; one in 200 carries the rare tag and the rare country, every row a common one of each.
            await seed.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO "SearchDocuments" ("EntityType", "EntityId", "Title", "CountryIds", "TagIds", "CreatedOnUtc", "UpdatedOnUtc")
                SELECT 'Partners', gen_random_uuid(), 'Row ' || g,
                       CASE WHEN g % 200 = 0 THEN ARRAY[{rareCountry}, {world.CountryId}]::uuid[] ELSE ARRAY[{world.CountryId}]::uuid[] END,
                       CASE WHEN g % 200 = 0 THEN ARRAY[{rare}, {world.Red}]::uuid[] ELSE ARRAY[{world.Red}]::uuid[] END,
                       {T0}, {T0}
                FROM generate_series(1, 10000) AS g
                """);
            await seed.Database.ExecuteSqlRawAsync("ANALYZE \"SearchDocuments\"");
        }

        var capture = new CommandCapture();
        await using var context = new SrmDbContext(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql(world.ConnectionString).AddInterceptors(capture).Options);
        var matched = await context.SearchDocuments
            .Where(SearchFilterCompiler.Compile(All(Cond(SearchField.Tag, SearchOperator.In, Id(rare))), context, null, Now))
            .Select(d => d.EntityId)
            .ToListAsync();
        Assert.Equal(50, matched.Count);

        var plan = await ExplainAsync(context, capture.Last!);
        Assert.Contains("Bitmap Index Scan on \"IX_SearchDocuments_TagIds\"", plan);

        var byCountry = await context.SearchDocuments
            .Where(SearchFilterCompiler.Compile(
                All(Cond(SearchField.Country, SearchOperator.In, Id(rareCountry))), context, null, Now))
            .Select(d => d.EntityId)
            .ToListAsync();
        Assert.Equal(50, byCountry.Count);
        var countryPlan = await ExplainAsync(context, capture.Last!);
        Assert.Contains("Bitmap Index Scan on \"IX_SearchDocuments_CountryIds\"", countryPlan);
    }

    /// <summary>EXPLAINs the exact command EF sent, with its parameters.</summary>
    private static async Task<string> ExplainAsync(SrmDbContext context, SentCommand sent)
    {
        var connection = context.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        await using var explain = connection.CreateCommand();
        explain.CommandText = "EXPLAIN " + sent.CommandText;
        foreach (var (name, value) in sent.Parameters)
        {
            var copy = explain.CreateParameter();
            copy.ParameterName = name;
            copy.Value = value;
            explain.Parameters.Add(copy);
        }

        var lines = new List<string>();
        await using var reader = await explain.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            lines.Add(reader.GetString(0));
        }

        return string.Join('\n', lines);
    }

    private sealed record SentCommand(string CommandText, IReadOnlyList<(string Name, object? Value)> Parameters);

    /// <summary>Copies the text and parameter values of the last reader command (the command itself is disposed
    /// once the query completes).</summary>
    private sealed class CommandCapture : DbCommandInterceptor
    {
        public SentCommand? Last { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Last = new SentCommand(
                command.CommandText,
                command.Parameters.Cast<DbParameter>().Select(p => (p.ParameterName, (object?)p.Value)).ToList());
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
