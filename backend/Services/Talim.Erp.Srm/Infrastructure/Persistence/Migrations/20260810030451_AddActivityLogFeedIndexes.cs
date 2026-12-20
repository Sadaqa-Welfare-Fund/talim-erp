using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Talim.Erp.Srm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddActivityLogFeedIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_TaskActivityLogs_OccurredOnUtc_Id",
                table: "TaskActivityLogs",
                columns: new[] { "OccurredOnUtc", "Id" },
                descending: new[] { true, true });

            migrationBuilder.CreateIndex(
                name: "IX_ProjectActivityLogs_OccurredOnUtc_Id",
                table: "ProjectActivityLogs",
                columns: new[] { "OccurredOnUtc", "Id" },
                descending: new[] { true, true });

            migrationBuilder.CreateIndex(
                name: "IX_PartnerActivityLogs_OccurredOnUtc_Id",
                table: "PartnerActivityLogs",
                columns: new[] { "OccurredOnUtc", "Id" },
                descending: new[] { true, true });

            migrationBuilder.CreateIndex(
                name: "IX_ContactActivityLogs_OccurredOnUtc_Id",
                table: "ContactActivityLogs",
                columns: new[] { "OccurredOnUtc", "Id" },
                descending: new[] { true, true });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignActivityLogs_OccurredOnUtc_Id",
                table: "CampaignActivityLogs",
                columns: new[] { "OccurredOnUtc", "Id" },
                descending: new[] { true, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TaskActivityLogs_OccurredOnUtc_Id",
                table: "TaskActivityLogs");

            migrationBuilder.DropIndex(
                name: "IX_ProjectActivityLogs_OccurredOnUtc_Id",
                table: "ProjectActivityLogs");

            migrationBuilder.DropIndex(
                name: "IX_PartnerActivityLogs_OccurredOnUtc_Id",
                table: "PartnerActivityLogs");

            migrationBuilder.DropIndex(
                name: "IX_ContactActivityLogs_OccurredOnUtc_Id",
                table: "ContactActivityLogs");

            migrationBuilder.DropIndex(
                name: "IX_CampaignActivityLogs_OccurredOnUtc_Id",
                table: "CampaignActivityLogs");
        }
    }
}
