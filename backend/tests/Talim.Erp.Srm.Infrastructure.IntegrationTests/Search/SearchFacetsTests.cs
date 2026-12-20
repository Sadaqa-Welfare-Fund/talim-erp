using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;
using Talim.Erp.Srm.Application.Common.Search.Filters;
using Talim.Erp.Srm.Infrastructure.Search;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests.Search;

/// <summary>
/// The field facets over real Postgres 16 (spec §4.4): status (exactly one selected type), tags, countries and
/// responsible, top N each, over exactly the page's rows — readable ∩ selected types, the text match and the filter.
/// Array facets are unnested server-side. <c>SearchDocuments</c> is emptied before every test.
/// </summary>
public sealed class SearchFacetsTests(SearchCaptureFixture world)
    : IClassFixture<SearchCaptureFixture>, IAsyncLifetime
{
    private static readonly DateTimeOffset T0 = SearchTestHarness.T0;
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid Wash = Guid.NewGuid();
    private static readonly Guid Health = Guid.NewGuid();
    private static readonly Guid Kenya = Guid.NewGuid();
    private static readonly Guid Somalia = Guid.NewGuid();
    private static readonly Guid Amina = Guid.NewGuid();
    private static readonly Guid Omar = Guid.NewGuid();

    private readonly SearchTestHarness _harness = new(world);

    public async Task InitializeAsync()
    {
        await using var context = _harness.CreatePlainContext();
        await context.Database.ExecuteSqlRawAsync("TRUNCATE \"SearchDocuments\"");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // ── Seeding ──

    private sealed record Doc(SrmModule Type)
    {
        public Guid Id { get; init; } = Guid.NewGuid();
        public string Title { get; init; } = "Water row";
        public string? Status { get; init; }
        public Guid? Responsible { get; init; }
        public Guid[] Countries { get; init; } = [];
        public Guid[] Tags { get; init; } = [];
    }

    private async Task InsertAsync(params Doc[] docs)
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
                    ("EntityType", "EntityId", "Title", "Status", "ResponsibleUserId", "CountryIds", "TagIds",
                     "CreatedOnUtc", "UpdatedOnUtc")
                VALUES (@type, @id, @title, @status, @responsible, @countries, @tags, @t0, @t0)
                """;
            Add(command, "type", doc.Type.Name);
            Add(command, "id", doc.Id);
            Add(command, "title", doc.Title);
            Add(command, "status", doc.Status);
            Add(command, "responsible", doc.Responsible);
            Add(command, "countries", doc.Countries);
            Add(command, "tags", doc.Tags);
            Add(command, "t0", T0);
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

    private static SearchCriteria Criteria(
        IReadOnlyCollection<SrmModule>? readable = null,
        IReadOnlyCollection<SrmModule>? selected = null,
        SearchFilter? filter = null,
        string? q = null)
    {
        var tokens = q is null ? [] : SearchTokenizer.Tokenize(q);
        return new SearchCriteria(
            q, tokens, readable ?? SrmModule.List.ToList(), selected, SearchSort.Updated, filter, null, Now);
    }

    private async Task<(SearchFacetCounts Facets, CommandRecorder Commands)> FacetsAsync(
        SearchCriteria criteria, int top = 10)
    {
        var recorder = new CommandRecorder();
        await using var context = new Persistence.SrmDbContext(
            new DbContextOptionsBuilder<Persistence.SrmDbContext>()
                .UseNpgsql(world.ConnectionString)
                .AddInterceptors(recorder)
                .Options);
        var facets = await new SearchReadRepository(context).FacetsAsync(criteria, top, CancellationToken.None);
        return (facets, recorder);
    }

    private static (Guid, int)[] Pairs(IEnumerable<SearchIdCount> buckets) => [.. buckets.Select(b => (b.Id, b.Count))];

    // ── Tests ──

    [Fact]
    public async Task Tags_countries_and_responsible_are_counted_over_the_filtered_rows_only()
    {
        await InsertAsync(
            new Doc(SrmModule.Projects)
            {
                Status = "InProgress", Responsible = Amina, Tags = [Wash, Health], Countries = [Kenya],
            },
            new Doc(SrmModule.Projects) { Status = "InProgress", Responsible = Amina, Tags = [Wash], Countries = [Kenya, Somalia] },
            new Doc(SrmModule.Tasks) { Status = "InProgress", Responsible = Omar, Tags = [Wash] },
            new Doc(SrmModule.Partners) { Status = "Active", Tags = [Health], Countries = [Somalia] },
            // Filtered out by status: its tag, country and user must not be counted.
            new Doc(SrmModule.Projects) { Status = "Completed", Responsible = Omar, Tags = [Health], Countries = [Somalia] },
            // Filtered out by q.
            new Doc(SrmModule.Projects) { Title = "Unrelated", Status = "InProgress", Responsible = Omar, Tags = [Wash] });

        var filter = new SearchFilter(SearchMatch.All,
        [
            new SearchFieldCondition(SearchField.Status, SearchOperator.In,
                [new SearchStatusValue(null, "InProgress"), new SearchStatusValue(null, "Active")]),
        ]);

        var (facets, _) = await FacetsAsync(Criteria(filter: filter, q: "water"));

        Assert.Equal([(Wash, 3), (Health, 2)], Pairs(facets.Tags));
        Assert.Equal(
            new[] { (Kenya, 2), (Somalia, 2) }.OrderByDescending(p => p.Item2).ThenBy(p => p.Item1.ToString()),
            Pairs(facets.Countries));
        Assert.Equal([(Amina, 2), (Omar, 1)], Pairs(facets.Responsible));
        Assert.Null(facets.Statuses);
    }

    [Fact]
    public async Task An_unreadable_type_contributes_nothing_to_any_facet()
    {
        await InsertAsync(
            new Doc(SrmModule.Partners) { Status = "Active", Tags = [Wash], Countries = [Kenya] },
            new Doc(SrmModule.Notes) { Responsible = Omar, Tags = [Health] },
            new Doc(SrmModule.Projects) { Status = "Draft", Responsible = Amina, Tags = [Health], Countries = [Somalia] });

        var (facets, _) = await FacetsAsync(Criteria(readable: [SrmModule.Partners]));

        Assert.Equal([(Wash, 1)], Pairs(facets.Tags));
        Assert.Equal([(Kenya, 1)], Pairs(facets.Countries));
        Assert.Empty(facets.Responsible);

        var (one, _) = await FacetsAsync(Criteria(readable: [SrmModule.Partners], selected: [SrmModule.Partners]));
        Assert.Equal([("Active", 1)], one.Statuses!.Select(s => (s.Key, s.Count)));
    }

    [Fact]
    public async Task The_selected_types_restrict_the_facets_unlike_the_type_facet()
    {
        await InsertAsync(
            new Doc(SrmModule.Partners) { Tags = [Wash] },
            new Doc(SrmModule.Projects) { Tags = [Wash, Health], Responsible = Amina },
            new Doc(SrmModule.Tasks) { Tags = [Health], Responsible = Omar });

        var (facets, _) = await FacetsAsync(Criteria(selected: [SrmModule.Projects, SrmModule.Tasks]));

        Assert.Equal(
            new[] { (Wash, 1), (Health, 2) }.OrderByDescending(p => p.Item2),
            Pairs(facets.Tags));
        Assert.Equal(2, facets.Responsible.Count);
    }

    [Fact]
    public async Task The_status_facet_needs_exactly_one_selected_type_that_has_statuses()
    {
        await InsertAsync(
            new Doc(SrmModule.Projects) { Status = "InProgress" },
            new Doc(SrmModule.Projects) { Status = "InProgress" },
            new Doc(SrmModule.Projects) { Status = "Draft" },
            new Doc(SrmModule.Projects) { Status = "Completed" },
            new Doc(SrmModule.Tasks) { Status = "Pending" },
            new Doc(SrmModule.Notes));

        var (none, noneCommands) = await FacetsAsync(Criteria());
        var (two, _) = await FacetsAsync(Criteria(selected: [SrmModule.Projects, SrmModule.Tasks]));
        var (one, oneCommands) = await FacetsAsync(Criteria(selected: [SrmModule.Projects]));
        var (notes, notesCommands) = await FacetsAsync(Criteria(selected: [SrmModule.Notes]));

        Assert.Null(none.Statuses);
        Assert.Null(two.Statuses);
        Assert.Equal(
            [("InProgress", 2), ("Completed", 1), ("Draft", 1)],
            one.Statuses!.Select(s => (s.Key, s.Count)));
        Assert.Null(notes.Statuses);

        // One query per facet: three without the status facet, four with it; never more.
        Assert.Equal(3, noneCommands.Count);
        Assert.Equal(4, oneCommands.Count);
        Assert.Equal(3, notesCommands.Count);
    }

    [Fact]
    public async Task Each_facet_keeps_the_top_buckets_by_count_with_ties_by_id()
    {
        // Tag i is carried by i + 1 rows (i = 0..11): the top 10 are tags 11..2 with counts 12..3.
        var tags = Enumerable.Range(0, 12).Select(_ => Guid.NewGuid()).ToArray();
        var docs = new List<Doc>();
        for (var row = 0; row < 12; row++)
        {
            docs.Add(new Doc(SrmModule.Partners) { Tags = [.. tags.Where((_, i) => i >= row)] });
        }

        await InsertAsync([.. docs]);

        var (facets, _) = await FacetsAsync(Criteria(), top: 10);

        Assert.Equal(10, facets.Tags.Count);
        Assert.Equal(
            Enumerable.Range(2, 10).Reverse().Select(i => (tags[i], i + 1)),
            Pairs(facets.Tags));

        // Ties: three tags on exactly one row each come back by id ascending (Postgres uuid order).
        await InitializeAsync();
        var tied = Enumerable.Range(0, 3).Select(_ => Guid.NewGuid()).ToArray();
        await InsertAsync(new Doc(SrmModule.Partners) { Tags = tied });
        var (ties, _) = await FacetsAsync(Criteria(), top: 2);
        Assert.Equal(
            tied.OrderBy(id => id.ToString(), StringComparer.Ordinal).Take(2),
            ties.Tags.Select(t => t.Id));
    }

    [Fact]
    public async Task The_array_facets_are_unnested_and_grouped_in_sql()
    {
        await InsertAsync(new Doc(SrmModule.Partners) { Tags = [Wash], Countries = [Kenya] });

        var (_, commands) = await FacetsAsync(Criteria());

        var arrays = commands.Texts.Where(t => t.Contains("unnest", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.Equal(2, arrays.Count);
        Assert.All(arrays, sql => Assert.Contains("GROUP BY", sql, StringComparison.Ordinal));
        Assert.All(commands.Texts, sql => Assert.Contains("LIMIT", sql, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Nothing_is_queried_without_a_readable_type_or_with_an_empty_selection()
    {
        await InsertAsync(new Doc(SrmModule.Partners) { Tags = [Wash] });

        var (unreadable, unreadableCommands) = await FacetsAsync(Criteria(readable: []));
        var (empty, emptyCommands) = await FacetsAsync(Criteria(selected: []));

        Assert.Null(unreadable.Statuses);
        Assert.Empty(unreadable.Tags);
        Assert.Empty(empty.Tags);
        Assert.Null(empty.Statuses);
        Assert.Equal(0, unreadableCommands.Count);
        Assert.Equal(0, emptyCommands.Count);
    }

    [Fact]
    public async Task Rows_without_a_responsible_user_are_not_a_bucket()
    {
        await InsertAsync(
            new Doc(SrmModule.Projects) { Responsible = Amina },
            new Doc(SrmModule.Projects),
            new Doc(SrmModule.Partners));

        var (facets, _) = await FacetsAsync(Criteria());

        Assert.Equal([(Amina, 1)], Pairs(facets.Responsible));
        Assert.Empty(facets.Tags);
        Assert.Empty(facets.Countries);
    }

    private sealed class CommandRecorder : DbCommandInterceptor
    {
        public List<string> Texts { get; } = [];

        public int Count => Texts.Count;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Texts.Add(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
