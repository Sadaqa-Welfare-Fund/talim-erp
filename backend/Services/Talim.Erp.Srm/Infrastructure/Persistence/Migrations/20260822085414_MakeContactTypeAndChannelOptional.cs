using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Talim.Erp.Srm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MakeContactTypeAndChannelOptional : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Widening only: existing rows keep their values, so there is nothing to backfill going up. Down
            // is a different story — see its own comment: it is lossy, not merely capable of failing.
            migrationBuilder.AlterColumn<string>(
                name: "PreferredChannel",
                table: "Contacts",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30);

            migrationBuilder.AlterColumn<string>(
                name: "ContactType",
                table: "Contacts",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Lossy, not just capable of failing: neither SmartEnum has an empty-named member, and both
            // converters call FromName(v, ignoreCase: true) — a plain string default (e.g. "") would write a
            // value that throws SmartEnumNotFoundException on every future read of that row, statistics query
            // included. So reverting invents a real answer for contacts that never had one: PreferredChannel
            // backfills to Email, ContactType to Other, chosen only because they are legal members, not
            // because either is a truthful guess. Anyone running Down is trading "some contacts have no
            // preference" for "some contacts have a wrong one" — a deliberate, visible substitution, not the
            // silent corruption a bare default would have produced.
            migrationBuilder.Sql(
                "UPDATE \"Contacts\" SET \"PreferredChannel\" = 'Email' WHERE \"PreferredChannel\" IS NULL;");
            migrationBuilder.Sql(
                "UPDATE \"Contacts\" SET \"ContactType\" = 'Other' WHERE \"ContactType\" IS NULL;");

            migrationBuilder.AlterColumn<string>(
                name: "PreferredChannel",
                table: "Contacts",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ContactType",
                table: "Contacts",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true);
        }
    }
}
