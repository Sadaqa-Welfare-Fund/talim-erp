using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Talim.Erp.Srm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPartnerAssessmentScore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AssessmentScore",
                table: "Partners",
                type: "numeric(3,2)",
                precision: 3,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Partners_AssessmentScore",
                table: "Partners",
                column: "AssessmentScore");

            // Backfill. Without it, a partner rated before this column existed reads null — indistinguishable
            // from never rated — until its next rating happens to arrive.
            //
            // This is unavoidably a SECOND expression of PartnerAssessmentScoreCalculator, which is the one
            // duplication this feature otherwise refuses. It is not trusted to stay in step: an integration
            // test seeds ratings, runs this statement, and asserts every partner's result equals the C# fold
            // over the same data. If the two ever diverge, that test fails rather than the number quietly
            // being wrong.
            //
            // Two ROUNDs, matching the calculator exactly: each criterion's mean is rounded before the means
            // are averaged, so the stored total is reproducible by hand from the published breakdown. Postgres
            // ROUND on numeric is half-away-from-zero, which is the MidpointRounding the calculator names.
            // Soft-deleted ratings are excluded here because the global query filter that normally does it is
            // an EF concern and does not exist in SQL.
            migrationBuilder.Sql(
                """
                UPDATE "Partners" AS p
                SET "AssessmentScore" = s."Score"
                FROM (
                    SELECT c."PartnerId", ROUND(AVG(c."CriterionAverage"), 2) AS "Score"
                    FROM (
                        SELECT r."PartnerId",
                               r."AssessmentCriterionId",
                               ROUND(AVG(r."Score"::numeric), 2) AS "CriterionAverage"
                        FROM "PartnerAssessmentRatings" AS r
                        WHERE r."IsDeleted" = FALSE
                        GROUP BY r."PartnerId", r."AssessmentCriterionId"
                    ) AS c
                    GROUP BY c."PartnerId"
                ) AS s
                WHERE p."Id" = s."PartnerId";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Partners_AssessmentScore",
                table: "Partners");

            migrationBuilder.DropColumn(
                name: "AssessmentScore",
                table: "Partners");
        }
    }
}
