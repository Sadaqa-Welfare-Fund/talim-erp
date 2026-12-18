using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Talim.Erp.Identity.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MapXminConcurrencyToken : Migration
    {
        // Snapshot-only migration: it records the "xmin" concurrency-token shadow property
        // (see AuthzMapVersionConfiguration) in the model snapshot. xmin is a PostgreSQL
        // system column that already exists on every row, so no DDL must run — the
        // scaffolded AddColumn/DropColumn operations were removed intentionally.

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
