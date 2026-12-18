using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Talim.Erp.Srm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EnforceCatalogueNameUniquenessCaseInsensitively : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TaskTypes_Name",
                table: "TaskTypes");

            migrationBuilder.DropIndex(
                name: "IX_Tags_Name",
                table: "Tags");

            migrationBuilder.DropIndex(
                name: "IX_RedFlags_Name",
                table: "RedFlags");

            migrationBuilder.DropIndex(
                name: "IX_ProjectTypes_Name",
                table: "ProjectTypes");

            migrationBuilder.DropIndex(
                name: "IX_ProgramAreas_Name",
                table: "ProgramAreas");

            migrationBuilder.DropIndex(
                name: "IX_PartnerTypes_Name",
                table: "PartnerTypes");

            migrationBuilder.DropIndex(
                name: "IX_Languages_Name",
                table: "Languages");

            migrationBuilder.DropIndex(
                name: "IX_DocumentTypes_Name",
                table: "DocumentTypes");

            migrationBuilder.DropIndex(
                name: "IX_Countries_Name",
                table: "Countries");

            migrationBuilder.DropIndex(
                name: "IX_CampaignTypes_Name",
                table: "CampaignTypes");

            migrationBuilder.DropIndex(
                name: "IX_AssessmentCriteria_PartnerTypeId_Name",
                table: "AssessmentCriteria");

            migrationBuilder.AddColumn<string>(
                name: "NormalizedName",
                table: "TaskTypes",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                computedColumnSql: "lower(\"Name\")",
                stored: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedName",
                table: "Tags",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                computedColumnSql: "lower(\"Name\")",
                stored: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedName",
                table: "RedFlags",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true,
                computedColumnSql: "lower(\"Name\")",
                stored: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedName",
                table: "ProjectTypes",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                computedColumnSql: "lower(\"Name\")",
                stored: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedName",
                table: "ProgramAreas",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true,
                computedColumnSql: "lower(\"Name\")",
                stored: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedName",
                table: "PartnerTypes",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true,
                computedColumnSql: "lower(\"Name\")",
                stored: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedName",
                table: "Languages",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true,
                computedColumnSql: "lower(\"Name\")",
                stored: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedName",
                table: "DocumentTypes",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true,
                computedColumnSql: "lower(\"Name\")",
                stored: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedName",
                table: "Countries",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true,
                computedColumnSql: "lower(\"Name\")",
                stored: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedName",
                table: "CampaignTypes",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                computedColumnSql: "lower(\"Name\")",
                stored: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedName",
                table: "AssessmentCriteria",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true,
                computedColumnSql: "lower(\"Name\")",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaskTypes_NormalizedName",
                table: "TaskTypes",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tags_NormalizedName",
                table: "Tags",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RedFlags_NormalizedName",
                table: "RedFlags",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjectTypes_NormalizedName",
                table: "ProjectTypes",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramAreas_NormalizedName",
                table: "ProgramAreas",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PartnerTypes_NormalizedName",
                table: "PartnerTypes",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Languages_NormalizedName",
                table: "Languages",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentTypes_NormalizedName",
                table: "DocumentTypes",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Countries_NormalizedName",
                table: "Countries",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CampaignTypes_NormalizedName",
                table: "CampaignTypes",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentCriteria_PartnerTypeId_NormalizedName",
                table: "AssessmentCriteria",
                columns: new[] { "PartnerTypeId", "NormalizedName" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TaskTypes_NormalizedName",
                table: "TaskTypes");

            migrationBuilder.DropIndex(
                name: "IX_Tags_NormalizedName",
                table: "Tags");

            migrationBuilder.DropIndex(
                name: "IX_RedFlags_NormalizedName",
                table: "RedFlags");

            migrationBuilder.DropIndex(
                name: "IX_ProjectTypes_NormalizedName",
                table: "ProjectTypes");

            migrationBuilder.DropIndex(
                name: "IX_ProgramAreas_NormalizedName",
                table: "ProgramAreas");

            migrationBuilder.DropIndex(
                name: "IX_PartnerTypes_NormalizedName",
                table: "PartnerTypes");

            migrationBuilder.DropIndex(
                name: "IX_Languages_NormalizedName",
                table: "Languages");

            migrationBuilder.DropIndex(
                name: "IX_DocumentTypes_NormalizedName",
                table: "DocumentTypes");

            migrationBuilder.DropIndex(
                name: "IX_Countries_NormalizedName",
                table: "Countries");

            migrationBuilder.DropIndex(
                name: "IX_CampaignTypes_NormalizedName",
                table: "CampaignTypes");

            migrationBuilder.DropIndex(
                name: "IX_AssessmentCriteria_PartnerTypeId_NormalizedName",
                table: "AssessmentCriteria");

            migrationBuilder.DropColumn(
                name: "NormalizedName",
                table: "TaskTypes");

            migrationBuilder.DropColumn(
                name: "NormalizedName",
                table: "Tags");

            migrationBuilder.DropColumn(
                name: "NormalizedName",
                table: "RedFlags");

            migrationBuilder.DropColumn(
                name: "NormalizedName",
                table: "ProjectTypes");

            migrationBuilder.DropColumn(
                name: "NormalizedName",
                table: "ProgramAreas");

            migrationBuilder.DropColumn(
                name: "NormalizedName",
                table: "PartnerTypes");

            migrationBuilder.DropColumn(
                name: "NormalizedName",
                table: "Languages");

            migrationBuilder.DropColumn(
                name: "NormalizedName",
                table: "DocumentTypes");

            migrationBuilder.DropColumn(
                name: "NormalizedName",
                table: "Countries");

            migrationBuilder.DropColumn(
                name: "NormalizedName",
                table: "CampaignTypes");

            migrationBuilder.DropColumn(
                name: "NormalizedName",
                table: "AssessmentCriteria");

            migrationBuilder.CreateIndex(
                name: "IX_TaskTypes_Name",
                table: "TaskTypes",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tags_Name",
                table: "Tags",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RedFlags_Name",
                table: "RedFlags",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjectTypes_Name",
                table: "ProjectTypes",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProgramAreas_Name",
                table: "ProgramAreas",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PartnerTypes_Name",
                table: "PartnerTypes",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Languages_Name",
                table: "Languages",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentTypes_Name",
                table: "DocumentTypes",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Countries_Name",
                table: "Countries",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CampaignTypes_Name",
                table: "CampaignTypes",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentCriteria_PartnerTypeId_Name",
                table: "AssessmentCriteria",
                columns: new[] { "PartnerTypeId", "Name" },
                unique: true);
        }
    }
}
