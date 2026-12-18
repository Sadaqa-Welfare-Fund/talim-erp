using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Talim.Erp.Srm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTaskStatusMachine : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BlockReason",
                table: "Tasks",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BlockedByUserId",
                table: "Tasks",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "BlockedOnUtc",
                table: "Tasks",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancellationReason",
                table: "Tasks",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CancelledByUserId",
                table: "Tasks",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CancelledOnUtc",
                table: "Tasks",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CompletedOnUtc",
                table: "Tasks",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsBlocked",
                table: "Tasks",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "TaskActivityLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TaskId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    OccurredOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskActivityLogs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_IsBlocked",
                table: "Tasks",
                column: "IsBlocked");

            migrationBuilder.CreateIndex(
                name: "IX_TaskActivityLogs_TaskId_OccurredOnUtc",
                table: "TaskActivityLogs",
                columns: new[] { "TaskId", "OccurredOnUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TaskActivityLogs");

            migrationBuilder.DropIndex(
                name: "IX_Tasks_IsBlocked",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "BlockReason",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "BlockedByUserId",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "BlockedOnUtc",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "CancellationReason",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "CancelledByUserId",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "CancelledOnUtc",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "CompletedOnUtc",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "IsBlocked",
                table: "Tasks");
        }
    }
}
