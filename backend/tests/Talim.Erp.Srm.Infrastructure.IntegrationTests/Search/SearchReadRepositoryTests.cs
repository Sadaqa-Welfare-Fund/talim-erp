using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Search;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests.Search;

/// <summary>
/// The search read side over real Postgres 16 (spec §3.4, §3.6): matching (accents, case, AND, short tokens by word
/// start, LIKE escaping), ranking, browse mode, the type facet, stable pagination, quick groups and the batched
/// ancestor lookups. <c>SearchDocuments</c> is seeded by raw INSERT and emptied before every test, so each test
/// owns the whole index.
/// </summary>
public sealed class SearchReadRepositoryTests(SearchCaptureFixture world)
    : IClassFixture<SearchCaptureFixture>, IAsyncLifetime
{
    private static readonly DateTimeOffset T0 = new(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly SearchTestHarness _harness = new(world);

    public async Task InitializeAsync()
    {
        await using var context = _harness.CreatePlainContext();
        await context.Database.ExecuteSqlRawAsync("TRUNCATE \"SearchDocuments\"");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // ── Seeding and helpers ──

    private sealed record Seed(
        SrmModule Type,
        string Title,
        string? Code = null,
        string? Body = null,
        DateTimeOffset? Updated = null,
        Guid? Id = null);

    private async Task<Guid> InsertAsync(Seed seed) => (await InsertAsync([seed]))[0];

    private async Task<IReadOnlyList<Guid>> InsertAsync(IEnumerable<Seed> seeds)
    {
        await using var context = _harness.CreatePlainContext();
        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();

        var ids = new List<Guid>();
        foreach (var seed in seeds)
        {
            var id = seed.Id ?? Guid.NewGuid();
            await using var command = connection.CreateCommand();
            command.CommandText =
                """
                INSERT INTO "SearchDocuments"
                    ("EntityType", "EntityId", "Title", "Code", "Body", "CountryIds", "TagIds", "CreatedOnUtc", "UpdatedOnUtc")
                VALUES (@type, @id, @title, @code, @body, ARRAY[]::uuid[], ARRAY[]::uuid[], @updated, @updated)
                """;
            AddParameter(command, "type", seed.Type.Name);
            AddParameter(command, "id", id);
            AddParameter(command, "title", seed.Title);
            AddParameter(command, "code", seed.Code);
            AddParameter(command, "body", seed.Body);
            AddParameter(command, "updated", seed.Updated ?? T0);
            await command.ExecuteNonQueryAsync();
            ids.Add(id);
        }

        return ids;
    }

    private static void AddParameter(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }

    private async Task<T> WithRepositoryAsync<T>(Func<SearchReadRepository, Task<T>> act)
    {
        await using var context = _harness.CreatePlainContext();
        return await act(new SearchReadRepository(context));
    }

    /// <summary>Builds criteria exactly as the handler will: normalise in the database, tokenise in C#.</summary>
    private async Task<SearchCriteria> CriteriaAsync(
        string q,
        IReadOnlyCollection<SrmModule>? readable = null,
        IReadOnlyCollection<SrmModule>? selected = null,
        SearchSort sort = SearchSort.Relevance)
    {
        var normalized = await WithRepositoryAsync(r => r.NormalizeAsync(q, CancellationToken.None));
        return new SearchCriteria(
            normalized,
            SearchTokenizer.Tokenize(normalized ?? string.Empty),
            readable ?? SrmModule.List.ToList(),
            selected,
            sort);
    }

    private Task<SearchPage> SearchAsync(SearchCriteria criteria, int pageNumber = 1, int pageSize = 20) =>
        WithRepositoryAsync(r => r.SearchAsync(criteria, pageNumber, pageSize, CancellationToken.None));

    private async Task<IReadOnlyList<Guid>> IdsAsync(string q, SearchSort sort = SearchSort.Relevance) =>
        (await SearchAsync(await CriteriaAsync(q, sort: sort))).Rows.Select(r => r.EntityId).ToList();

    // ── Normalisation and DbFunction translation ──

    [Fact]
    public async Task NormalizeAsync_folds_accents_and_case_and_trims()
    {
        Assert.Equal("agua sao tome", await WithRepositoryAsync(r => r.NormalizeAsync("  Água SÃO Tomé ", default)));
        Assert.Null(await WithRepositoryAsync(r => r.NormalizeAsync("   ", default)));
    }

    [Fact]
    public async Task Mapped_db_functions_translate_in_linq()
    {
        await InsertAsync(new Seed(SrmModule.Projects, "Água Potável"));
        await using var context = _harness.CreatePlainContext();

        var matching = await context.SearchDocuments
            .CountAsync(d => SrmDbContext.SearchNormalize(d.Title) == d.TitleNorm);
        var similarity = await context.SearchDocuments
            .Select(d => SrmDbContext.WordSimilarity("agua potavel", d.TitleNorm))
            .SingleAsync();

        Assert.Equal(1, matching);
        Assert.Equal(1.0, similarity, 3);
    }

    // ── Matching ──

    [Fact]
    public async Task Matching_is_accent_and_case_insensitive()
    {
        var hit = await InsertAsync(new Seed(SrmModule.Partners, "Água Potável São Tomé"));
        await InsertAsync(new Seed(SrmModule.Partners, "Something else"));

        Assert.Equal([hit], await IdsAsync("AGUA potavel"));
        Assert.Equal([hit], await IdsAsync("são TOMÉ"));
    }

    [Fact]
    public async Task All_tokens_must_match()
    {
        var both = await InsertAsync(new Seed(SrmModule.Partners, "Red apple orchard"));
        await InsertAsync(new Seed(SrmModule.Partners, "Red car garage"));

        Assert.Equal([both], await IdsAsync("red apple"));
    }

    [Fact]
    public async Task Long_token_matches_body_and_code_substrings()
    {
        var inBody = await InsertAsync(new Seed(SrmModule.Notes, "Visit", Body: "the waterpump broke"));
        var inCode = await InsertAsync(new Seed(SrmModule.Projects, "Wells", Code: "2026-PUMP-01"));

        Assert.Equal(new[] { inBody, inCode }.Order(), (await IdsAsync("pump")).Order());
    }

    [Fact]
    public async Task Short_token_matches_word_starts_including_after_a_dash()
    {
        var project = await InsertAsync(new Seed(SrmModule.Projects, "Wells", Code: "2026-WASH-KE-07"));
        var word = await InsertAsync(new Seed(SrmModule.Partners, "Kenya Relief"));
        await InsertAsync(new Seed(SrmModule.Partners, "Bike shop"));

        Assert.Equal(new[] { project, word }.Order(), (await IdsAsync("ke")).Order());
        Assert.Equal([project], await IdsAsync("WASH KE"));
    }

    [Fact]
    public async Task Like_wildcards_in_the_query_match_literally()
    {
        var percent = await InsertAsync(new Seed(SrmModule.Partners, "a%b plan"));
        var underscore = await InsertAsync(new Seed(SrmModule.Partners, "a_b plan"));
        await InsertAsync(new Seed(SrmModule.Partners, "axb plan"));
        await InsertAsync(new Seed(SrmModule.Partners, "ab plan"));

        Assert.Equal([percent], await IdsAsync("a%b"));
        Assert.Equal([underscore], await IdsAsync("a_b"));
        Assert.Equal([percent], await IdsAsync("a%b plan"));
    }

    [Fact]
    public async Task Punctuation_only_query_is_browse_mode()
    {
        var older = await InsertAsync(new Seed(SrmModule.Partners, "One", Updated: T0));
        var newer = await InsertAsync(new Seed(SrmModule.Partners, "Two", Updated: T0.AddHours(1)));

        var criteria = await CriteriaAsync("--");

        Assert.Empty(criteria.Tokens);
        Assert.Equal([newer, older], (await SearchAsync(criteria)).Rows.Select(r => r.EntityId));
    }

    // ── Ranking ──

    [Fact]
    public async Task Exact_code_ranks_first()
    {
        var titled = await InsertAsync(
            new Seed(SrmModule.Documents, "2026-WASH-KE-07 report", Updated: T0.AddDays(5)));
        var coded = await InsertAsync(
            new Seed(SrmModule.Projects, "Wells", Code: "2026-WASH-KE-07", Updated: T0));

        Assert.Equal([coded, titled], await IdsAsync("2026-wash-ke-07"));
    }

    [Fact]
    public async Task Title_containing_every_token_beats_a_body_match()
    {
        var bodyOnly = await InsertAsync(
            new Seed(SrmModule.Notes, "Misc", Body: "the water pump broke", Updated: T0.AddDays(5)));
        var title = await InsertAsync(new Seed(SrmModule.Projects, "Water pump repair", Updated: T0));

        Assert.Equal([title, bodyOnly], await IdsAsync("water pump"));
    }

    [Fact]
    public async Task Closer_title_ranks_above_a_newer_looser_title()
    {
        var loose = await InsertAsync(
            new Seed(SrmModule.Projects, "Pumping station for the northern district", Updated: T0.AddDays(5)));
        var close = await InsertAsync(new Seed(SrmModule.Projects, "Pump", Updated: T0));

        Assert.Equal([close, loose], await IdsAsync("pump"));
    }

    [Fact]
    public async Task Ties_fall_back_to_updated_then_type_then_id()
    {
        var newer = await InsertAsync(new Seed(SrmModule.Projects, "Pump", Updated: T0.AddDays(1)));
        var partner = await InsertAsync(new Seed(SrmModule.Partners, "Pump", Updated: T0));
        var project = await InsertAsync(new Seed(SrmModule.Projects, "Pump", Updated: T0));

        Assert.Equal([newer, partner, project], await IdsAsync("pump"));
    }

    [Fact]
    public async Task Updated_sort_ignores_rank()
    {
        var exact = await InsertAsync(new Seed(SrmModule.Projects, "Pump", Code: "pump", Updated: T0));
        var newer = await InsertAsync(new Seed(SrmModule.Notes, "x", Body: "pump", Updated: T0.AddDays(1)));

        Assert.Equal([newer, exact], await IdsAsync("pump", SearchSort.Updated));
    }

    [Fact]
    public async Task Browse_mode_orders_by_updated_then_type_then_id_whatever_the_sort()
    {
        var ids = await InsertAsync(
        [
            new Seed(SrmModule.Projects, "B", Updated: T0),
            new Seed(SrmModule.Campaigns, "A", Updated: T0),
            new Seed(SrmModule.Partners, "C", Updated: T0.AddDays(1)),
            new Seed(SrmModule.Campaigns, "D", Updated: T0),
        ]);
        // Postgres orders uuids by their canonical text.
        var campaigns = new[] { ids[1], ids[3] }.OrderBy(id => id.ToString(), StringComparer.Ordinal).ToList();
        var expected = new[] { ids[2], campaigns[0], campaigns[1], ids[0] };

        Assert.Equal(expected, await IdsAsync(string.Empty, SearchSort.Relevance));
        Assert.Equal(expected, await IdsAsync(string.Empty, SearchSort.Updated));
    }

    // ── Types and facet ──

    [Fact]
    public async Task Unreadable_type_is_absent_from_rows_and_counts()
    {
        await InsertAsync(new Seed(SrmModule.Partners, "Pump partner"));
        var project = await InsertAsync(new Seed(SrmModule.Projects, "Pump project"));
        var note = await InsertAsync(new Seed(SrmModule.Notes, "Pump note"));

        var page = await SearchAsync(await CriteriaAsync("pump", readable: [SrmModule.Projects, SrmModule.Notes]));

        Assert.Equal(new[] { project, note }.Order(), page.Rows.Select(r => r.EntityId).Order());
        Assert.Equal(
            new Dictionary<SrmModule, int> { [SrmModule.Projects] = 1, [SrmModule.Notes] = 1 },
            page.TypeCounts);
    }

    [Fact]
    public async Task Selected_types_restrict_rows_but_not_the_type_facet()
    {
        await InsertAsync(new Seed(SrmModule.Partners, "Pump partner"));
        var project = await InsertAsync(new Seed(SrmModule.Projects, "Pump project"));
        await InsertAsync(new Seed(SrmModule.Projects, "Valve project"));

        var page = await SearchAsync(await CriteriaAsync("pump", selected: [SrmModule.Projects]));

        Assert.Equal([project], page.Rows.Select(r => r.EntityId));
        Assert.Equal(
            new Dictionary<SrmModule, int> { [SrmModule.Partners] = 1, [SrmModule.Projects] = 1 },
            page.TypeCounts);
    }

    [Fact]
    public async Task Empty_selection_returns_no_rows_but_keeps_the_type_facet()
    {
        await InsertAsync(new Seed(SrmModule.Partners, "Pump partner"));
        await InsertAsync(new Seed(SrmModule.Projects, "Pump project"));

        var page = await SearchAsync(await CriteriaAsync("pump", selected: []));

        Assert.Empty(page.Rows);
        Assert.Equal(
            new Dictionary<SrmModule, int> { [SrmModule.Partners] = 1, [SrmModule.Projects] = 1 },
            page.TypeCounts);
    }

    [Fact]
    public async Task Tokens_without_a_normalized_query_are_rejected()
    {
        var criteria = new SearchCriteria(
            null, [new SearchToken("pump", false)], SrmModule.List.ToList(), null, SearchSort.Relevance);

        await Assert.ThrowsAsync<ArgumentException>(() => SearchAsync(criteria));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            WithRepositoryAsync(r => r.QuickAsync(criteria, 3, CancellationToken.None)));
    }

    [Fact]
    public async Task No_readable_type_returns_nothing()
    {
        await InsertAsync(new Seed(SrmModule.Partners, "Pump partner"));

        var page = await SearchAsync(await CriteriaAsync("pump", readable: []));

        Assert.Empty(page.Rows);
        Assert.Empty(page.TypeCounts);
    }

    [Fact]
    public async Task Rows_carry_the_document_columns()
    {
        var id = await InsertAsync(new Seed(SrmModule.Projects, "Pump", Code: "2026-P-01", Body: "Body", Updated: T0));

        var row = Assert.Single((await SearchAsync(await CriteriaAsync("pump"))).Rows);

        Assert.Equal(SrmModule.Projects, row.Type);
        Assert.Equal(id, row.EntityId);
        Assert.Equal("Pump", row.Title);
        Assert.Equal("2026-P-01", row.Code);
        Assert.Equal("Body", row.Body);
        Assert.Equal(T0, row.UpdatedOnUtc);
    }

    // ── Stable pagination ──

    [Theory]
    [InlineData("pump")]
    [InlineData("")]
    public async Task Stable_pagination_with_ties_has_no_duplicates_or_gaps(string q)
    {
        var seeded = await InsertAsync(Enumerable.Range(0, 25)
            .Select(i => new Seed(i % 2 == 0 ? SrmModule.Projects : SrmModule.Partners, "Pump", Updated: T0)));
        var criteria = await CriteriaAsync(q);

        var paged = new List<Guid>();
        for (var page = 1; page <= 4; page++)
        {
            paged.AddRange((await SearchAsync(criteria, page, 7)).Rows.Select(r => r.EntityId));
        }

        var whole = (await SearchAsync(criteria, 1, 100)).Rows.Select(r => r.EntityId).ToList();
        Assert.Equal(25, paged.Count);
        Assert.Equal(paged.Count, paged.Distinct().Count());
        Assert.Equal(seeded.Order(), paged.Order());
        Assert.Equal(whole, paged);
    }

    // ── Quick ──

    [Fact]
    public async Task Quick_caps_rows_per_type_counts_every_hit_and_orders_groups_by_best_hit()
    {
        await InsertAsync(Enumerable.Range(0, 5)
            .Select(i => new Seed(SrmModule.Notes, $"x {i}", Body: "pump", Updated: T0.AddDays(i))));
        var exact = await InsertAsync(new Seed(SrmModule.Projects, "Wells", Code: "pump", Updated: T0));
        await InsertAsync(new Seed(SrmModule.Projects, "Pump two", Updated: T0));
        await InsertAsync(new Seed(SrmModule.Partners, "Pump partner", Updated: T0));
        await InsertAsync(new Seed(SrmModule.Campaigns, "Unrelated", Updated: T0));

        var groups = await WithRepositoryAsync(async r =>
            await r.QuickAsync(await CriteriaAsync("pump"), 3, CancellationToken.None));

        Assert.Equal(
            [SrmModule.Projects, SrmModule.Partners, SrmModule.Notes],
            groups.Select(g => g.Type));
        Assert.Equal([2, 1, 5], groups.Select(g => g.Count));
        Assert.Equal([2, 1, 3], groups.Select(g => g.Rows.Count));
        Assert.Equal(exact, groups[0].Rows[0].EntityId);
        Assert.All(groups, g => Assert.All(g.Rows, row => Assert.Equal(g.Type, row.Type)));
    }

    [Fact]
    public async Task Quick_respects_readable_and_selected_types()
    {
        await InsertAsync(new Seed(SrmModule.Partners, "Pump partner"));
        await InsertAsync(new Seed(SrmModule.Projects, "Pump project"));
        await InsertAsync(new Seed(SrmModule.Notes, "Pump note"));

        var groups = await WithRepositoryAsync(async r => await r.QuickAsync(
            await CriteriaAsync(
                "pump",
                readable: [SrmModule.Projects, SrmModule.Notes],
                selected: [SrmModule.Partners, SrmModule.Projects]),
            5,
            CancellationToken.None));

        var group = Assert.Single(groups);
        Assert.Equal(SrmModule.Projects, group.Type);
    }

    [Fact]
    public async Task Quick_with_an_empty_selection_returns_no_groups()
    {
        await InsertAsync(new Seed(SrmModule.Partners, "Pump partner"));

        var groups = await WithRepositoryAsync(async r =>
            await r.QuickAsync(await CriteriaAsync("pump", selected: []), 3, CancellationToken.None));

        Assert.Empty(groups);
    }

    [Fact]
    public async Task Quick_in_browse_mode_orders_groups_by_most_recent_row()
    {
        await InsertAsync(new Seed(SrmModule.Partners, "Older", Updated: T0));
        await InsertAsync(new Seed(SrmModule.Notes, "Newer", Updated: T0.AddDays(1)));

        var groups = await WithRepositoryAsync(async r =>
            await r.QuickAsync(await CriteriaAsync("--"), 5, CancellationToken.None));

        Assert.Equal([SrmModule.Notes, SrmModule.Partners], groups.Select(g => g.Type));
    }

    // ── Ancestors ──

    [Fact]
    public async Task Ancestors_are_batched_one_query_per_source_table()
    {
        var seed = await _harness.CreateAllWithoutCaptureAsync();
        var otherTask = Guid.NewGuid();
        SearchRow[] rows =
        [
            Row(SrmModule.Notes, taskId: seed.Task),
            Row(SrmModule.Documents, taskId: otherTask),
            Row(SrmModule.Tasks, contactId: seed.Contact),
            Row(SrmModule.Projects, partnerId: seed.Partner, campaignId: seed.Campaign),
        ];

        var counter = new CommandCounter();
        await using var context = new SrmDbContext(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql(world.ConnectionString)
            .AddInterceptors(counter)
            .Options);
        var ancestors = await new SearchReadRepository(context).GetAncestorsAsync(rows, CancellationToken.None);

        Assert.Equal(3, counter.Count);
        var task = Assert.Single(ancestors.Tasks).Value;
        Assert.Equal(new SearchOwnerLinks(seed.Task, null, null, seed.Project, null), task);
        var project = Assert.Single(ancestors.Projects).Value;
        Assert.Equal(new SearchOwnerLinks(seed.Project, seed.Partner, seed.Campaign, null, null), project);
        var contact = Assert.Single(ancestors.Contacts).Value;
        Assert.Equal(new SearchOwnerLinks(seed.Contact, seed.Partner, null, null, null), contact);
    }

    [Fact]
    public async Task Ancestors_need_no_query_when_rows_own_nothing_to_walk()
    {
        var counter = new CommandCounter();
        await using var context = new SrmDbContext(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql(world.ConnectionString)
            .AddInterceptors(counter)
            .Options);

        var ancestors = await new SearchReadRepository(context).GetAncestorsAsync(
            [Row(SrmModule.Partners), Row(SrmModule.Contacts, partnerId: Guid.NewGuid())],
            CancellationToken.None);

        Assert.Equal(0, counter.Count);
        Assert.Empty(ancestors.Tasks);
        Assert.Empty(ancestors.Projects);
        Assert.Empty(ancestors.Contacts);
    }

    private static SearchRow Row(
        SrmModule type,
        Guid? partnerId = null,
        Guid? campaignId = null,
        Guid? projectId = null,
        Guid? contactId = null,
        Guid? taskId = null) =>
        new(type, Guid.NewGuid(), "t", null, null, null, null,
            partnerId, campaignId, projectId, contactId, taskId, T0);

    private sealed class CommandCounter : DbCommandInterceptor
    {
        public int Count { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Count++;
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
