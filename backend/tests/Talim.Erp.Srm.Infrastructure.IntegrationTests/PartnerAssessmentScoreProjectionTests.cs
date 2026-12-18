using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Interceptors;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Events;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The stored score, against real Postgres. Three things live here that nothing else can prove: the SQL
/// backfill agrees with the C# fold, the list's ordering puts unrated partners last in both directions, and a
/// tied page does not repeat or drop a row.
/// </summary>
public sealed class PartnerAssessmentScoreProjectionTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 8, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql(_db.GetConnectionString())
            .AddInterceptors(
                new SoftDeleteInterceptor(new StubCurrentUser(null), new FixedClock(Now)),
                new AuditableEntityInterceptor(new StubCurrentUser(null), new FixedClock(Now)))
            .Options);

    private sealed record Seed(Guid PartnerId, Guid CriterionId, Guid OtherCriterionId);

    private static async Task<Seed> SeedAsync(SrmDbContext context, string name)
    {
        var country = Country.Create($"Kenya-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var countryCity = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var type = PartnerType.Create($"NGO-{Guid.NewGuid():N}");
        context.Countries.Add(country);
        context.Cities.Add(countryCity);
        context.PartnerTypes.Add(type);
        await context.SaveChangesAsync();

        var partner = PartnerTestData.ValidPartner(country.Id, countryCity.Id, type.Id, name);
        var criterion = AssessmentCriterion.Create(type.Id, "Communication");
        var other = AssessmentCriterion.Create(type.Id, "Distribution");
        context.Partners.Add(partner);
        context.AssessmentCriteria.AddRange(criterion, other);
        await context.SaveChangesAsync();

        return new Seed(partner.Id, criterion.Id, other.Id);
    }

    private static void Rate(SrmDbContext context, Seed seed, Guid criterionId, params int[] scores)
    {
        foreach (var score in scores)
        {
            context.PartnerAssessmentRatings.Add(PartnerAssessmentRating.Create(
                seed.PartnerId, criterionId, "Financial Controls", score, score <= 2 ? "evidence" : null, Guid.NewGuid(), Now));
        }
    }

    /// <summary>
    /// The migration's backfill is a second expression of <c>PartnerAssessmentScoreCalculator</c> — the one
    /// duplication this feature accepts. This is what keeps it honest: seed ratings, re-run the statement, and
    /// assert it lands on exactly what the C# fold produces over the same aggregates.
    /// </summary>
    [Fact]
    public async Task Backfill_agrees_with_the_calculator()
    {
        Guid ratedId;
        Guid unratedId;

        await using (var context = CreateContext())
        {
            var rated = await SeedAsync(context, $"Rated-{Guid.NewGuid():N}");
            var unrated = await SeedAsync(context, $"Unrated-{Guid.NewGuid():N}");
            ratedId = rated.PartnerId;
            unratedId = unrated.PartnerId;

            // 2, 2, 5 → 3.00 on one criterion; 1, 2 → 1.50 on the other. Macro → 2.25.
            Rate(context, rated, rated.CriterionId, 2, 2, 5);
            Rate(context, rated, rated.OtherCriterionId, 1, 2);

            // A retracted rating must not reach the backfill either — the SQL filters IsDeleted itself,
            // because the global query filter is an EF concern that does not exist in SQL.
            var doomed = PartnerAssessmentRating.Create(
                rated.PartnerId, rated.CriterionId, "Financial Controls", 5, null, Guid.NewGuid(), Now);
            context.PartnerAssessmentRatings.Add(doomed);
            await context.SaveChangesAsync();

            context.PartnerAssessmentRatings.Remove(doomed);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            // The migration already ran at fixture setup, before any of these rows existed. Re-running the
            // statement is what exercises it against data.
            await context.Database.ExecuteSqlRawAsync(BackfillSql);
        }

        await using (var context = CreateContext())
        {
            var ratings = new PartnerAssessmentRatingRepository(context);
            var expected = PartnerAssessmentScoreCalculator.Calculate(
                await ratings.GetCriterionAveragesAsync(ratedId, CancellationToken.None));

            var stored = await context.Partners.AsNoTracking().SingleAsync(p => p.Id == ratedId);
            var never = await context.Partners.AsNoTracking().SingleAsync(p => p.Id == unratedId);

            Assert.Equal(2.25m, expected);
            Assert.Equal(expected, stored.AssessmentScore);
            Assert.Null(never.AssessmentScore);
        }
    }

    /// <summary>Unrated partners land last whichever way the sort points. Postgres would otherwise put nulls
    /// last on ASC and first on DESC, opening a "best first" list with everyone nobody has rated.</summary>
    [Fact]
    public async Task Sorting_by_score_puts_unrated_partners_last_in_both_directions()
    {
        Guid highId;
        Guid lowId;
        Guid unratedId;

        await using (var context = CreateContext())
        {
            var high = await SeedAsync(context, $"AAA-high-{Guid.NewGuid():N}");
            var low = await SeedAsync(context, $"BBB-low-{Guid.NewGuid():N}");
            var unrated = await SeedAsync(context, $"CCC-unrated-{Guid.NewGuid():N}");
            highId = high.PartnerId;
            lowId = low.PartnerId;
            unratedId = unrated.PartnerId;

            Rate(context, high, high.CriterionId, 5);
            Rate(context, low, low.CriterionId, 1);
            await context.SaveChangesAsync();

            await context.Database.ExecuteSqlRawAsync(BackfillSql);
        }

        await using (var context = CreateContext())
        {
            var repository = new PartnerRepository(context);

            var descending = await repository.ListAsync(Spec("assessmentScore", "desc"), CancellationToken.None);
            Assert.Equal([highId, lowId, unratedId], descending.Select(p => p.Id));

            var ascending = await repository.ListAsync(Spec("assessmentScore", "asc"), CancellationToken.None);
            Assert.Equal([lowId, highId, unratedId], ascending.Select(p => p.Id));

            // An unknown field degrades to the default rather than erroring — here, name ascending, which the
            // seeded names (AAA/BBB/CCC) make observable.
            var unknown = await repository.ListAsync(Spec("nonsense", "desc"), CancellationToken.None);
            Assert.Equal([highId, lowId, unratedId], unknown.Select(p => p.Id));
        }
    }

    /// <summary>Partners tied on a score have no defined order without the Id tie-break, and offset paging
    /// then returns one of them twice and another never. `paged-query-ordering` is the rule; this is the
    /// behaviour it protects.</summary>
    [Fact]
    public async Task Partners_tied_on_a_score_page_without_repeating_or_dropping()
    {
        var ids = new List<Guid>();

        await using (var context = CreateContext())
        {
            for (var i = 0; i < 5; i++)
            {
                var seed = await SeedAsync(context, $"Tied-{i}-{Guid.NewGuid():N}");
                ids.Add(seed.PartnerId);
                Rate(context, seed, seed.CriterionId, 4);
            }

            await context.SaveChangesAsync();
            await context.Database.ExecuteSqlRawAsync(BackfillSql);
        }

        await using (var context = CreateContext())
        {
            var repository = new PartnerRepository(context);

            var page1 = await repository.ListAsync(Spec("assessmentScore", "desc", 1, 2), CancellationToken.None);
            var page2 = await repository.ListAsync(Spec("assessmentScore", "desc", 2, 2), CancellationToken.None);
            var page3 = await repository.ListAsync(Spec("assessmentScore", "desc", 3, 2), CancellationToken.None);

            var walked = page1.Concat(page2).Concat(page3).Select(p => p.Id).ToList();

            Assert.Equal(walked.Count, walked.Distinct().Count());
            Assert.All(ids, id => Assert.Contains(id, walked));
        }
    }

    /// <summary>
    /// The property the whole change exists to hold: the stored column equals what the read computes, after a
    /// recording and after a retraction, including for a partner rated on a criterion that was later retired.
    /// <para>
    /// <strong>What this does and does not exercise.</strong> No suite in this project runs the Mediator
    /// pipeline — every handler test drives handlers directly and flushes through the context, because
    /// <c>EfRepository.SaveChangesAsync</c> only stages. So the sequence <c>TransactionBehavior</c> performs is
    /// reproduced here by hand: stage, flush, then run the projection. That is the ordering the design depends
    /// on, and running the projection before the flush is exactly the bug it would otherwise hide.
    /// </para>
    /// <para>
    /// What it therefore does not prove is that the pipeline dispatches the events at all. That is covered from
    /// the other side: <c>PartnerAssessmentScoreProjectorTests</c> asserts both write paths register an event
    /// and that both handlers reach the projector, and Mediator's generator fails the build for an event with
    /// no handler.
    /// </para>
    /// </summary>
    [Fact]
    public async Task Stored_score_equals_computed_score_after_both_write_paths()
    {
        Guid partnerId;
        Guid criterionId;
        Guid retiredCriterionId;
        Guid doomedRatingId;

        await using (var context = CreateContext())
        {
            var seed = await SeedAsync(context, $"Property-{Guid.NewGuid():N}");
            partnerId = seed.PartnerId;
            criterionId = seed.CriterionId;
            retiredCriterionId = seed.OtherCriterionId;

            Rate(context, seed, criterionId, 5, 4);
            Rate(context, seed, retiredCriterionId, 1);

            var doomed = PartnerAssessmentRating.Create(partnerId, criterionId, "Financial Controls", 1, "evidence", Guid.NewGuid(), Now);
            context.PartnerAssessmentRatings.Add(doomed);
            await context.SaveChangesAsync();
            doomedRatingId = doomed.Id;

            // Retiring a criterion must not move the score: it stops the asking, not the counting.
            var retired = await context.AssessmentCriteria.SingleAsync(c => c.Id == retiredCriterionId);
            retired.Update(retired.Name, isActive: false);
            await context.SaveChangesAsync();
        }

        // ── after recording ──────────────────────────────────────────────────
        await using (var context = CreateContext())
        {
            await RefreshAndAssertAgreementAsync(context, partnerId);
        }

        // ── after retracting ─────────────────────────────────────────────────
        await using (var context = CreateContext())
        {
            var ratings = new PartnerAssessmentRatingRepository(context);
            var doomed = await ratings.GetVisibleByIdAsync(doomedRatingId, CancellationToken.None);
            await ratings.DeleteAsync(doomed!, CancellationToken.None);

            // The flush comes first, exactly as TransactionBehavior orders it. Projecting before this line
            // would aggregate the pre-retraction state and store a number one write behind.
            await context.SaveChangesAsync();

            await RefreshAndAssertAgreementAsync(context, partnerId);
        }

        // ── retracting everything returns the column to absent, not zero ──────
        await using (var context = CreateContext())
        {
            foreach (var rating in await context.PartnerAssessmentRatings
                         .Where(r => r.PartnerId == partnerId).ToListAsync())
            {
                context.PartnerAssessmentRatings.Remove(rating);
            }

            await context.SaveChangesAsync();
            await RefreshAndAssertAgreementAsync(context, partnerId);

            var partner = await context.Partners.SingleAsync(p => p.Id == partnerId);
            Assert.Null(partner.AssessmentScore);
        }
    }

    /// <summary>
    /// The property that makes the batch's repeated recomputes safe to accept. Recording N ratings raises N
    /// recorded events, and every one of them refreshes the same partner — redundantly, since they all drain
    /// after the flush and so read identical state. This asserts the redundancy is inert: refreshing three
    /// times lands on the same number as refreshing once, and on the same number the read computes.
    /// <para>
    /// It is deliberately <em>not</em> an assertion that the recompute runs once. It does not, by design — see
    /// the change's design note. If that is ever collapsed, this test must keep passing unchanged.
    /// </para>
    /// </summary>
    [Fact]
    public async Task Repeating_the_refresh_within_one_state_changes_nothing()
    {
        Guid partnerId;

        await using (var context = CreateContext())
        {
            var seed = await SeedAsync(context, $"Batch-{Guid.NewGuid():N}");
            partnerId = seed.PartnerId;

            // One save, as a batch writes them.
            Rate(context, seed, seed.CriterionId, 5, 4);
            Rate(context, seed, seed.OtherCriterionId, 2);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            await RefreshAndAssertAgreementAsync(context, partnerId);
            var afterFirst = (await context.Partners.AsNoTracking().SingleAsync(p => p.Id == partnerId))
                .AssessmentScore;

            // The second and third events of the same batch.
            await RefreshAndAssertAgreementAsync(context, partnerId);
            await RefreshAndAssertAgreementAsync(context, partnerId);

            var afterThird = (await context.Partners.AsNoTracking().SingleAsync(p => p.Id == partnerId))
                .AssessmentScore;

            Assert.Equal(afterFirst, afterThird);
        }
    }

    /// <summary>
    /// The same ratings recorded as one batch and one at a time reach the same stored score. This is what lets
    /// the write shape change without the score meaning anything different — a batch is N appends, and the
    /// arithmetic reads rows rather than requests.
    /// </summary>
    [Fact]
    public async Task A_batch_and_the_same_ratings_recorded_singly_reach_the_same_score()
    {
        Guid batchedId;
        Guid drippedId;

        await using (var context = CreateContext())
        {
            var batched = await SeedAsync(context, $"Batched-{Guid.NewGuid():N}");
            batchedId = batched.PartnerId;

            // One save for the whole submission.
            Rate(context, batched, batched.CriterionId, 2, 2, 5);
            Rate(context, batched, batched.OtherCriterionId, 1, 2);
            await context.SaveChangesAsync();

            var dripped = await SeedAsync(context, $"Dripped-{Guid.NewGuid():N}");
            drippedId = dripped.PartnerId;

            // The same five judgements, one save each, as N separate requests would have written them.
            foreach (var score in new[] { 2, 2, 5 })
            {
                Rate(context, dripped, dripped.CriterionId, score);
                await context.SaveChangesAsync();
            }

            foreach (var score in new[] { 1, 2 })
            {
                Rate(context, dripped, dripped.OtherCriterionId, score);
                await context.SaveChangesAsync();
            }
        }

        await using (var context = CreateContext())
        {
            await RefreshAndAssertAgreementAsync(context, batchedId);
            await RefreshAndAssertAgreementAsync(context, drippedId);

            var batchedScore = (await context.Partners.AsNoTracking().SingleAsync(p => p.Id == batchedId))
                .AssessmentScore;
            var drippedScore = (await context.Partners.AsNoTracking().SingleAsync(p => p.Id == drippedId))
                .AssessmentScore;

            // 2,2,5 → 3.00 and 1,2 → 1.50; macro → 2.25, whichever way the rows arrived.
            Assert.Equal(2.25m, batchedScore);
            Assert.Equal(batchedScore, drippedScore);
        }
    }

    /// <summary>
    /// The derived risk level commits alongside the score, through the real projector and a real database.
    /// The unit tests prove <c>SetAssessmentScore</c> moves both fields; only this proves the value that
    /// reaches the column went through that setter rather than around it.
    /// </summary>
    [Fact]
    public async Task Recording_a_rating_moves_the_stored_risk_with_the_stored_score()
    {
        await using var context = CreateContext();
        var seed = await SeedAsync(context, $"RiskMoves-{Guid.NewGuid():N}");
        Rate(context, seed, seed.CriterionId, 2);
        await context.SaveChangesAsync();

        await RefreshAsync(context, seed.PartnerId);

        var partner = await context.Partners.AsNoTracking().SingleAsync(p => p.Id == seed.PartnerId);
        Assert.Equal(2.00m, partner.AssessmentScore);
        Assert.Equal(RiskLevel.High, partner.RiskLevel);
    }

    /// <summary>Retracting the last rating returns the partner to Unassessed — not to Low, and not to whatever
    /// band it last held.</summary>
    [Fact]
    public async Task Retracting_the_last_rating_returns_the_partner_to_unassessed()
    {
        await using var context = CreateContext();
        var seed = await SeedAsync(context, $"BackToUnassessed-{Guid.NewGuid():N}");
        Rate(context, seed, seed.CriterionId, 5);
        await context.SaveChangesAsync();
        await RefreshAsync(context, seed.PartnerId);

        Assert.Equal(
            RiskLevel.Low,
            (await context.Partners.AsNoTracking().SingleAsync(p => p.Id == seed.PartnerId)).RiskLevel);

        // Soft delete, the same way Backfill_agrees_with_the_calculator retires its doomed row: the repository
        // the projector reads through applies the global filter, so a removed rating is simply gone from it.
        foreach (var rating in await context.PartnerAssessmentRatings
                     .Where(r => r.PartnerId == seed.PartnerId).ToListAsync())
        {
            context.PartnerAssessmentRatings.Remove(rating);
        }

        await context.SaveChangesAsync();
        await RefreshAsync(context, seed.PartnerId);

        var partner = await context.Partners.AsNoTracking().SingleAsync(p => p.Id == seed.PartnerId);
        Assert.Null(partner.AssessmentScore);
        Assert.Equal(RiskLevel.Unassessed, partner.RiskLevel);
    }

    /// <summary>Runs the projection and flushes it, without asserting anything about the result.</summary>
    private static async Task RefreshAsync(SrmDbContext context, Guid partnerId)
    {
        await new PartnerAssessmentScoreProjector(
                new PartnerRepository(context),
                new PartnerAssessmentRatingRepository(context),
                Microsoft.Extensions.Logging.Abstractions.NullLogger<PartnerAssessmentScoreProjector>.Instance)
            .RefreshAsync(partnerId, Now, CancellationToken.None);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
    }

    /// <summary>Runs the projection and asserts the column it wrote equals the value the read computes from the
    /// same ratings — the two paths that must never answer differently.</summary>
    private static async Task RefreshAndAssertAgreementAsync(SrmDbContext context, Guid partnerId)
    {
        var partners = new PartnerRepository(context);
        var ratings = new PartnerAssessmentRatingRepository(context);

        await new PartnerAssessmentScoreProjector(
                partners, ratings,
                Microsoft.Extensions.Logging.Abstractions.NullLogger<PartnerAssessmentScoreProjector>.Instance)
            .RefreshAsync(partnerId, Now, CancellationToken.None);
        await context.SaveChangesAsync();

        var computed = PartnerAssessmentScoreCalculator.Calculate(
            await ratings.GetCriterionAveragesAsync(partnerId, CancellationToken.None));

        var stored = await context.Partners.AsNoTracking().SingleAsync(p => p.Id == partnerId);

        Assert.Equal(computed, stored.AssessmentScore);
    }

    private static PartnersListSpecification Spec(
        string? sortBy, string? direction, int pageNumber = 1, int pageSize = 50) =>
        new(null, null, null, null, null, null, null, null, null, null, null,
            pageNumber, pageSize, sortBy, direction);

    /// <summary>Kept verbatim beside the migration's copy. If the two drift, the first assertion in
    /// <see cref="Backfill_agrees_with_the_calculator"/> stops describing what ships.</summary>
    private const string BackfillSql =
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
        """;

    private sealed class StubCurrentUser(string? userId) : ICurrentUserProvider
    {
        public string? UserId => userId;
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
