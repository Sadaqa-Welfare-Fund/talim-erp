using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Talim.Erp.Srm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MakeContactLocationOptional : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Widening only: existing rows keep their values, so there is nothing to backfill going up.
            migrationBuilder.AlterColumn<Guid>(
                name: "CountryId",
                table: "Contacts",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "CityId",
                table: "Contacts",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Task 3's Down could invent a truthful-enough backfill: every SmartEnum here had a legal member
            // to fall back to. These columns cannot borrow that trick. CountryId and CityId are foreign keys —
            // any default this migration invented (Guid.Empty, or any other id) would have to name a real row
            // in Countries/Cities, and no such row can be assumed to exist in every environment this runs
            // against. Guessing a value and getting it wrong is worse here than elsewhere: it would silently
            // point a contact at somebody else's country.
            //
            // So Down does not backfill. It goes straight to NOT NULL and lets Postgres be the one to refuse:
            // if any contact currently holds a null CountryId or CityId, this ALTER COLUMN fails outright
            // ("column contains null values") and the migration aborts rather than writing a wrong answer.
            // The cost is that Down is unusable while such a row exists — reverting past this migration
            // requires first deciding, by hand, what to do with every contact that has no location (delete it,
            // or give it a real country/city id), because this migration cannot decide that safely on its own.
            migrationBuilder.AlterColumn<Guid>(
                name: "CountryId",
                table: "Contacts",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "CityId",
                table: "Contacts",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
