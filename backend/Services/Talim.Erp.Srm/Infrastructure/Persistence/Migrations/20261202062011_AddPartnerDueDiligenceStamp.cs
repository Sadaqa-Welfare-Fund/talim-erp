using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Talim.Erp.Srm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPartnerDueDiligenceStamp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DueDiligenceChangedByUserId",
                table: "Partners",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DueDiligenceChangedOnUtc",
                table: "Partners",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DueDiligenceChangedByUserId",
                table: "Partners");

            migrationBuilder.DropColumn(
                name: "DueDiligenceChangedOnUtc",
                table: "Partners");
        }
    }
}
