using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Talim.Erp.Srm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MakePartnerContactOptionalAndEnforceUniqueName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Phone",
                table: "Partners",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64);

            migrationBuilder.AlterColumn<string>(
                name: "AddressLine1",
                table: "Partners",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<Guid>(
                name: "AddressCountryId",
                table: "Partners",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "AddressCityId",
                table: "Partners",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            // The one hand-written statement here, and it is not optional.
            //
            // AddressCityId was added in 20260806110823 with a default of the empty Guid, because EF was adding
            // a NOT NULL column to a table that already had rows. That default outlives the AlterColumn above:
            // making a column nullable does not drop it. It was harmless while a partner always carried an
            // address, because the column then always travelled in the INSERT. It stops being harmless the
            // moment one does not: EF omits every address column when the owned Address is absent, so Postgres
            // applies this default, writes 00000000-0000-0000-0000-000000000000 into a foreign key, and the
            // insert dies with 23503 against FK_Partners_Cities_AddressCityId.
            //
            // AddressCountryId is dropped too even though it carries no default today, because this migration's
            // own Down() sets one on the way back — so without this the pair would be asymmetric across a
            // rollback, and the next forward run would reintroduce exactly this defect.
            migrationBuilder.Sql("ALTER TABLE \"Partners\" ALTER COLUMN \"AddressCityId\" DROP DEFAULT;");
            migrationBuilder.Sql("ALTER TABLE \"Partners\" ALTER COLUMN \"AddressCountryId\" DROP DEFAULT;");

            migrationBuilder.AddColumn<string>(
                name: "NormalizedName",
                table: "Partners",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true,
                computedColumnSql: "lower(\"Name\")",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "IX_Partners_NormalizedName",
                table: "Partners",
                column: "NormalizedName",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Partners_NormalizedName",
                table: "Partners");

            migrationBuilder.DropColumn(
                name: "NormalizedName",
                table: "Partners");

            migrationBuilder.AlterColumn<string>(
                name: "Phone",
                table: "Partners",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "AddressLine1",
                table: "Partners",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "AddressCountryId",
                table: "Partners",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "AddressCityId",
                table: "Partners",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
