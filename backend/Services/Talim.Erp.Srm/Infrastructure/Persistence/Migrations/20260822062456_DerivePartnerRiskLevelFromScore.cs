using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Talim.Erp.Srm.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DerivePartnerRiskLevelFromScore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // No schema change: adding the Unassessed member to the RiskLevel SmartEnum leaves the column a
            // varchar(20) holding the member name. This migration exists only to carry the data statement.
            //
            // Without the backfill a stored 'Low' has two indistinguishable provenances -- derived from a good
            // score, or left over from the old silent default -- and the field loses exactly the trustworthiness
            // that deriving it was meant to give.
            //
            // This CASE is unavoidably a SECOND expression of RiskLevel.ForScore, and nothing enforces that the
            // two agree. PartnerRiskLevelBackfillTests keeps a verbatim copy of this statement in its own
            // BackfillSql constant, seeds a partner in every band and asserts each row equals the C# function.
            // That pins ForScore against the SQL as written there -- not against this statement, which the
            // test's MigrateAsync runs only over an empty table. If you edit the CASE below, edit that constant
            // too: the test cannot catch a drift between them, and will stay green while shipping a wrong risk
            // level.
            //
            // Same arrangement, and the same limitation, as the AssessmentScore backfill in
            // 20260802103005_AddPartnerAssessmentScore -- see PartnerAssessmentScoreProjectionTests.
            //
            // The statement raises no domain event and writes no activity-log row: it is raw SQL and never
            // reaches the aggregate. That is intended -- the log records transitions from here on, and
            // restating the whole base's history as if it happened at deploy time would be a fiction.
            migrationBuilder.Sql(
                """
                UPDATE "Partners" SET "RiskLevel" = CASE
                  WHEN "AssessmentScore" IS NULL THEN 'Unassessed'
                  WHEN "AssessmentScore" >= 4.0  THEN 'Low'
                  WHEN "AssessmentScore" >= 3.0  THEN 'Medium'
                  WHEN "AssessmentScore" >= 2.0  THEN 'High'
                  ELSE 'Critical' END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Deliberately empty. The hand-picked risk levels this migration overwrote exist nowhere else, so
            // there is nothing to restore. Reverting leaves the derived values in place, which is the only
            // consistent state available.
        }
    }
}
