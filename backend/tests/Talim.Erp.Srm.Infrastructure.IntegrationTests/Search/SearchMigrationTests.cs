using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests.Search;

/// <summary>
/// The <c>SearchDocuments</c> projection table, its pg_trgm/unaccent prerequisites and the normaliser function,
/// against real Postgres 16: the migration applies, the stored generated columns normalise, and Down removes the
/// table and function but leaves the extensions.
/// </summary>
public sealed class SearchMigrationTests : IAsyncLifetime
{
    /// <summary>The migration immediately before <c>AddSearchDocuments</c>.</summary>
    private const string PreviousMigration = "20261201044918_AddNoteDocuments";

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public Task InitializeAsync() => _db.StartAsync();

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    private static async Task<object?> ScalarAsync(SrmDbContext context, string sql)
    {
        var connection = context.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var value = await command.ExecuteScalarAsync();
        return value is DBNull ? null : value;
    }

    private static async Task InsertAsync(SrmDbContext context, string title, string? code, string? body)
    {
        var connection = context.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO "SearchDocuments"
                ("EntityType", "EntityId", "Title", "Code", "Body", "CountryIds", "TagIds", "CreatedOnUtc", "UpdatedOnUtc")
            VALUES ('Projects', @id, @title, @code, @body, ARRAY[]::uuid[], ARRAY[]::uuid[], now(), now())
            """;
        AddParameter(command, "id", Guid.NewGuid());
        AddParameter(command, "title", title);
        AddParameter(command, "code", code);
        AddParameter(command, "body", body);
        await command.ExecuteNonQueryAsync();
    }

    private static void AddParameter(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }

    [Fact]
    public async Task Migration_applies_on_pg16()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        Assert.Equal(1L, await ScalarAsync(context, "SELECT count(*) FROM pg_extension WHERE extname = 'pg_trgm'"));
        Assert.Equal(1L, await ScalarAsync(context, "SELECT count(*) FROM pg_extension WHERE extname = 'unaccent'"));
        Assert.Equal(
            1L,
            await ScalarAsync(context, "SELECT count(*) FROM pg_proc WHERE proname = 'srm_search_normalize' AND pronamespace = 'public'::regnamespace"));
        Assert.Equal(0L, await ScalarAsync(context, "SELECT count(*) FROM \"SearchDocuments\""));
    }

    [Fact]
    public async Task Generated_columns_normalise()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        await InsertAsync(context, "Água Potável", null, null);

        Assert.Equal("agua potavel", await ScalarAsync(context, "SELECT \"TitleNorm\" FROM \"SearchDocuments\""));
    }

    [Fact]
    public async Task TextNorm_with_null_code_and_body_is_the_normalised_title()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        await InsertAsync(context, "Água Potável", null, null);

        Assert.Equal("agua potavel", await ScalarAsync(context, "SELECT \"TextNorm\" FROM \"SearchDocuments\""));
    }

    [Fact]
    public async Task TextNorm_with_code_and_body_joins_all_three()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        await InsertAsync(context, "Title", "2026-WASH-KE-07", "Body");

        Assert.Equal("2026-wash-ke-07 title body", await ScalarAsync(context, "SELECT \"TextNorm\" FROM \"SearchDocuments\""));
    }

    [Fact]
    public async Task Down_succeeds_and_drops_table_and_function_but_keeps_extensions()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        await context.GetService<IMigrator>().MigrateAsync(PreviousMigration);

        Assert.Null(await ScalarAsync(context, "SELECT to_regclass('public.\"SearchDocuments\"')::text"));
        Assert.Equal(
            0L,
            await ScalarAsync(context, "SELECT count(*) FROM pg_proc WHERE proname = 'srm_search_normalize'"));
        Assert.Equal(1L, await ScalarAsync(context, "SELECT count(*) FROM pg_extension WHERE extname = 'pg_trgm'"));
        Assert.Equal(1L, await ScalarAsync(context, "SELECT count(*) FROM pg_extension WHERE extname = 'unaccent'"));
    }

    [Fact]
    public async Task Indexes_use_the_expected_methods_and_ordering()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        async Task<string> Def(string name) => (string)(await ScalarAsync(
            context, $"SELECT indexdef FROM pg_indexes WHERE tablename = 'SearchDocuments' AND indexname = '{name}'"))!;

        var text = await Def("IX_SearchDocuments_TextNorm");
        Assert.Contains("USING gin", text);
        Assert.Contains("gin_trgm_ops", text);
        Assert.Contains("USING gin", await Def("IX_SearchDocuments_TagIds"));
        Assert.Contains("USING gin", await Def("IX_SearchDocuments_CountryIds"));
        Assert.Contains("\"UpdatedOnUtc\" DESC", await Def("IX_SearchDocuments_EntityType_UpdatedOnUtc_EntityId"));
        Assert.Contains("\"UpdatedOnUtc\" DESC", await Def("IX_SearchDocuments_UpdatedOnUtc_EntityType_EntityId"));
    }
}
