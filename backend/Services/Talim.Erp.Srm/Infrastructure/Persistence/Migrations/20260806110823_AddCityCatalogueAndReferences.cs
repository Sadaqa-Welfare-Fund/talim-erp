using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Talim.Erp.Srm.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// DESTRUCTIVE by design (dev mode, recorded in the add-city-catalogue change): drops the free-text
    /// Contacts.City, Partners.AddressCity and Projects.Region columns — their values are lost, there being
    /// no way to backfill strings into a catalogue that starts empty — and adds required CityId references
    /// on Contacts and Partners. It therefore CANNOT apply onto a database holding Contacts/Partners rows
    /// (NOT NULL + FK violation; deleting rows would cascade into Restrict FKs from Notes/Documents/Tasks/
    /// Projects). Dev environments recreate their databases (drop the Postgres volume) before first run;
    /// CI migrates fresh Testcontainers databases and is unaffected.
    /// </summary>
    public partial class AddCityCatalogueAndReferences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Region",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "AddressCity",
                table: "Partners");

            migrationBuilder.DropColumn(
                name: "City",
                table: "Contacts");

            migrationBuilder.AddColumn<Guid>(
                name: "CityId",
                table: "Projects",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AddressCityId",
                table: "Partners",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CityId",
                table: "Contacts",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "Cities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CountryId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    NormalizedName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true, computedColumnSql: "lower(\"Name\")", stored: true),
                    CreatedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedOnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cities_Countries_CountryId",
                        column: x => x.CountryId,
                        principalTable: "Countries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Projects_CityId",
                table: "Projects",
                column: "CityId");

            migrationBuilder.CreateIndex(
                name: "IX_Partners_AddressCityId",
                table: "Partners",
                column: "AddressCityId");

            migrationBuilder.CreateIndex(
                name: "IX_Contacts_CityId",
                table: "Contacts",
                column: "CityId");

            migrationBuilder.CreateIndex(
                name: "IX_Cities_CountryId_NormalizedName",
                table: "Cities",
                columns: new[] { "CountryId", "NormalizedName" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Contacts_Cities_CityId",
                table: "Contacts",
                column: "CityId",
                principalTable: "Cities",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Partners_Cities_AddressCityId",
                table: "Partners",
                column: "AddressCityId",
                principalTable: "Cities",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Projects_Cities_CityId",
                table: "Projects",
                column: "CityId",
                principalTable: "Cities",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Contacts_Cities_CityId",
                table: "Contacts");

            migrationBuilder.DropForeignKey(
                name: "FK_Partners_Cities_AddressCityId",
                table: "Partners");

            migrationBuilder.DropForeignKey(
                name: "FK_Projects_Cities_CityId",
                table: "Projects");

            migrationBuilder.DropTable(
                name: "Cities");

            migrationBuilder.DropIndex(
                name: "IX_Projects_CityId",
                table: "Projects");

            migrationBuilder.DropIndex(
                name: "IX_Partners_AddressCityId",
                table: "Partners");

            migrationBuilder.DropIndex(
                name: "IX_Contacts_CityId",
                table: "Contacts");

            migrationBuilder.DropColumn(
                name: "CityId",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "AddressCityId",
                table: "Partners");

            migrationBuilder.DropColumn(
                name: "CityId",
                table: "Contacts");

            migrationBuilder.AddColumn<string>(
                name: "Region",
                table: "Projects",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AddressCity",
                table: "Partners",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "City",
                table: "Contacts",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");
        }
    }
}
