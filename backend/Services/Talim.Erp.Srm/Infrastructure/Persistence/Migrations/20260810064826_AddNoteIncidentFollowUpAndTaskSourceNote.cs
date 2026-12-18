using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Talim.Erp.Srm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNoteIncidentFollowUpAndTaskSourceNote : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SourceNoteId",
                table: "Tasks",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "FollowUpRequired",
                table: "Notes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsIncident",
                table: "Notes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_SourceNoteId",
                table: "Tasks",
                column: "SourceNoteId");

            migrationBuilder.AddForeignKey(
                name: "FK_Tasks_Notes_SourceNoteId",
                table: "Tasks",
                column: "SourceNoteId",
                principalTable: "Notes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Tasks_Notes_SourceNoteId",
                table: "Tasks");

            migrationBuilder.DropIndex(
                name: "IX_Tasks_SourceNoteId",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "SourceNoteId",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "FollowUpRequired",
                table: "Notes");

            migrationBuilder.DropColumn(
                name: "IsIncident",
                table: "Notes");
        }
    }
}
