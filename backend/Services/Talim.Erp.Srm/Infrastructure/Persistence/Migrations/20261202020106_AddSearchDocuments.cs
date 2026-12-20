using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Talim.Erp.Srm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSearchDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .Annotation("Npgsql:PostgresExtension:unaccent", ",,");

            // Semicolon-free SQL-standard body (Npgsql splits commands on ';'). Pinning the dictionary makes the
            // wrapper safely IMMUTABLE, which the stored generated columns require.
            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION public.srm_search_normalize(value text) RETURNS text
                LANGUAGE sql IMMUTABLE PARALLEL SAFE STRICT
                RETURN pg_catalog.lower(public.unaccent('public.unaccent'::regdictionary, value))
                """);

            migrationBuilder.CreateTable(
                name: "SearchDocuments",
                columns: table => new
                {
                    EntityType = table.Column<string>(type: "text", nullable: false),
                    EntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: true),
                    Body = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<string>(type: "text", nullable: true),
                    TypeId = table.Column<Guid>(type: "uuid", nullable: true),
                    Priority = table.Column<string>(type: "text", nullable: true),
                    IsPaused = table.Column<bool>(type: "boolean", nullable: true),
                    IsBlocked = table.Column<bool>(type: "boolean", nullable: true),
                    DueAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ResponsibleUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CountryIds = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    TagIds = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    PartnerId = table.Column<Guid>(type: "uuid", nullable: true),
                    CampaignId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: true),
                    ContactId = table.Column<Guid>(type: "uuid", nullable: true),
                    TaskId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    TitleNorm = table.Column<string>(type: "text", nullable: false, computedColumnSql: "public.srm_search_normalize(\"Title\")", stored: true),
                    TextNorm = table.Column<string>(type: "text", nullable: false, computedColumnSql: "public.srm_search_normalize(coalesce(\"Code\" || ' ', '') || \"Title\" || coalesce(' ' || \"Body\", ''))", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SearchDocuments", x => new { x.EntityType, x.EntityId });
                });

            migrationBuilder.CreateIndex(
                name: "IX_SearchDocuments_CampaignId",
                table: "SearchDocuments",
                column: "CampaignId");

            migrationBuilder.CreateIndex(
                name: "IX_SearchDocuments_ContactId",
                table: "SearchDocuments",
                column: "ContactId");

            migrationBuilder.CreateIndex(
                name: "IX_SearchDocuments_CountryIds",
                table: "SearchDocuments",
                column: "CountryIds")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "IX_SearchDocuments_EntityType_UpdatedOnUtc_EntityId",
                table: "SearchDocuments",
                columns: new[] { "EntityType", "UpdatedOnUtc", "EntityId" },
                descending: new[] { false, true, false });

            migrationBuilder.CreateIndex(
                name: "IX_SearchDocuments_PartnerId",
                table: "SearchDocuments",
                column: "PartnerId");

            migrationBuilder.CreateIndex(
                name: "IX_SearchDocuments_ProjectId",
                table: "SearchDocuments",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_SearchDocuments_ResponsibleUserId",
                table: "SearchDocuments",
                column: "ResponsibleUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SearchDocuments_TagIds",
                table: "SearchDocuments",
                column: "TagIds")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "IX_SearchDocuments_TaskId",
                table: "SearchDocuments",
                column: "TaskId");

            migrationBuilder.CreateIndex(
                name: "IX_SearchDocuments_TextNorm",
                table: "SearchDocuments",
                column: "TextNorm")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "IX_SearchDocuments_UpdatedOnUtc_EntityType_EntityId",
                table: "SearchDocuments",
                columns: new[] { "UpdatedOnUtc", "EntityType", "EntityId" },
                descending: new[] { true, false, false });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SearchDocuments");

            // After the table: its generated columns depend on the function. Extensions are deliberately kept.
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS public.srm_search_normalize(text)");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:unaccent", ",,");
        }
    }
}
