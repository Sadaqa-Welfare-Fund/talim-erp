using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Talim.Erp.Srm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DropPartnerLanguages : Migration
    {
        /// <inheritdoc />
        /// <remarks>
        /// <b>Destructive, and deliberately not migrated forward.</b> A partner's languages are now derived
        /// from what its linked, active contacts speak, so a language a partner claimed that no contact speaks
        /// is precisely what this change asserts was never true. Carrying the rows over would mean inventing
        /// contacts to justify them, and keeping them would mean the derived set disagreeing with itself the
        /// first time it is read.
        /// <para>
        /// The rows are not recoverable from the remaining data. <c>Down</c> recreates the table empty rather
        /// than restoring anything — reverting the schema does not revert the decision.
        /// </para>
        /// </remarks>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PartnerLanguages");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PartnerLanguages",
                columns: table => new
                {
                    PartnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    LanguageId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartnerLanguages", x => new { x.PartnerId, x.LanguageId });
                    table.ForeignKey(
                        name: "FK_PartnerLanguages_Languages_LanguageId",
                        column: x => x.LanguageId,
                        principalTable: "Languages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PartnerLanguages_Partners_PartnerId",
                        column: x => x.PartnerId,
                        principalTable: "Partners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PartnerLanguages_LanguageId",
                table: "PartnerLanguages",
                column: "LanguageId");
        }
    }
}
