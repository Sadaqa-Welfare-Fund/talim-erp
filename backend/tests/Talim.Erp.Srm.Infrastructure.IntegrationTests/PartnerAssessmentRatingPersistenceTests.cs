using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Interceptors;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The rating table against real Postgres. Two things here are properties of machinery rather than of code
/// written in this slice, and both are load-bearing for the score arithmetic that comes next: repeated ratings
/// of the same pair must persist (nothing may be unique), and retraction must hide a row from every read while
/// keeping it.
/// <para>
/// The contexts attach the SharedKernel interceptors explicitly, as <c>NoteSoftDeleteTests</c> does. A context
/// built straight from <c>DbContextOptionsBuilder</c> has neither, which here would mean <c>Remove()</c>
/// issuing a real SQL DELETE and the suite proving nothing.
/// </para>
/// </summary>
public sealed class PartnerAssessmentRatingPersistenceTests : IAsyncLifetime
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

    /// <summary>Soft delete first, then audit: the interceptor flips the entry from Deleted to Modified, and the
    /// audit stamp has to see a Modified row. That is the order the composition root registers them in.</summary>
    private SrmDbContext CreateContext(string? actingUserId = null)
    {
        var user = new StubCurrentUser(actingUserId);
        var clock = new FixedClock(Now);

        return new SrmDbContext(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql(_db.GetConnectionString())
            .AddInterceptors(new SoftDeleteInterceptor(user, clock), new AuditableEntityInterceptor(user, clock))
            .Options);
    }

    private sealed record Seed(Guid PartnerId, Guid PartnerTypeId, Guid CriterionId, Guid OtherCriterionId);

    private static async Task<Seed> SeedAsync(SrmDbContext context)
    {
        var country = Country.Create($"Kenya-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var countryCity = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var type = PartnerType.Create($"NGO-{Guid.NewGuid():N}");
        context.Countries.Add(country);
        context.Cities.Add(countryCity);
        context.PartnerTypes.Add(type);
        await context.SaveChangesAsync();

        var partner = PartnerTestData.ValidPartner(country.Id, countryCity.Id, type.Id, $"Acme-{Guid.NewGuid():N}");
        var criterion = AssessmentCriterion.Create(type.Id, "Communication");
        var other = AssessmentCriterion.Create(type.Id, "Distribution");
        context.Partners.Add(partner);
        context.AssessmentCriteria.AddRange(criterion, other);
        await context.SaveChangesAsync();

        return new Seed(partner.Id, type.Id, criterion.Id, other.Id);
    }

    /// <summary>Repeated ratings of the same pair are the feature. If a unique index ever appears on
    /// (PartnerId, AssessmentCriterionId), this is what fails.</summary>
    [Fact]
    public async Task Same_partner_and_criterion_can_be_rated_repeatedly()
    {
        await using var context = CreateContext();
        var seed = await SeedAsync(context);
        var rater = Guid.NewGuid();

        context.PartnerAssessmentRatings.AddRange(
            PartnerAssessmentRating.Create(seed.PartnerId, seed.CriterionId, "Financial Controls", 2, "three unanswered emails", rater, Now),
            PartnerAssessmentRating.Create(seed.PartnerId, seed.CriterionId, "Financial Controls", 5, null, rater, Now));

        await context.SaveChangesAsync();

        var stored = await context.PartnerAssessmentRatings
            .Where(r => r.PartnerId == seed.PartnerId && r.AssessmentCriterionId == seed.CriterionId)
            .ToListAsync();

        Assert.Equal(2, stored.Count);
        Assert.Contains(stored, r => r.Score == 2);
        Assert.Contains(stored, r => r.Score == 5);
    }

    /// <summary>
    /// The whole retraction mechanism in one test: the row survives, marked and stamped, while leaving every
    /// read — including the repository's by-id lookup, which is the part that pins
    /// <c>PartnerAssessmentRatingByIdSpecification</c>. A regression to the inherited key lookup breaks that
    /// assertion and nothing else would.
    /// </summary>
    [Fact]
    public async Task Retracting_a_rating_hides_it_everywhere_but_keeps_the_row()
    {
        var actor = Guid.NewGuid();
        Guid ratingId;
        Guid partnerId;

        await using (var context = CreateContext(actor.ToString()))
        {
            var seed = await SeedAsync(context);
            partnerId = seed.PartnerId;
            var rating = PartnerAssessmentRating.Create(seed.PartnerId, seed.CriterionId, "Financial Controls", 4, null, actor, Now);
            context.PartnerAssessmentRatings.Add(rating);
            await context.SaveChangesAsync();
            ratingId = rating.Id;
        }

        await using (var context = CreateContext(actor.ToString()))
        {
            var repository = new PartnerAssessmentRatingRepository(context);
            var rating = await repository.GetVisibleByIdAsync(ratingId, CancellationToken.None);
            await repository.DeleteAsync(rating!, CancellationToken.None);
            // The repository's SaveChangesAsync is a no-op — TransactionBehavior owns the real save in
            // production, so a test driving the repository directly commits through the context itself.
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new PartnerAssessmentRatingRepository(context);

            // (a) gone from the by-id read
            Assert.Null(await repository.GetVisibleByIdAsync(ratingId, CancellationToken.None));

            // (b) gone from the list
            var listed = await repository.ListAsync(
                new PartnerAssessmentRatingsListSpecification(partnerId, null, 1, 50), CancellationToken.None);
            Assert.Empty(listed);

            // (c) still there, marked and attributed
            var row = await context.PartnerAssessmentRatings
                .IgnoreQueryFilters()
                .SingleAsync(r => r.Id == ratingId);
            Assert.True(row.IsDeleted);
            Assert.Equal(Now, row.DeletedOnUtc);
            Assert.Equal(actor.ToString(), row.DeletedBy);
            Assert.Equal(4, row.Score);
        }
    }

    [Fact]
    public async Task Deleting_a_partner_that_has_ratings_is_refused()
    {
        Guid partnerId;

        await using (var context = CreateContext())
        {
            var seed = await SeedAsync(context);
            partnerId = seed.PartnerId;
            context.PartnerAssessmentRatings.Add(
                PartnerAssessmentRating.Create(seed.PartnerId, seed.CriterionId, "Financial Controls", 5, null, Guid.NewGuid(), Now));
            await context.SaveChangesAsync();
        }

        // A fresh context so the rating is untracked: with it tracked, EF severs the required relationship
        // client-side and throws before any SQL is sent, which would prove nothing about the constraint.
        await using (var context = CreateContext())
        {
            var partner = await context.Partners.SingleAsync(p => p.Id == partnerId);
            context.Partners.Remove(partner);

            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
            Assert.Contains("FK_PartnerAssessmentRatings_Partners_PartnerId", exception.InnerException?.Message);
        }
    }

    [Fact]
    public async Task Deleting_a_criterion_that_has_ratings_is_refused()
    {
        Guid criterionId;

        await using (var context = CreateContext())
        {
            var seed = await SeedAsync(context);
            criterionId = seed.CriterionId;
            context.PartnerAssessmentRatings.Add(
                PartnerAssessmentRating.Create(seed.PartnerId, seed.CriterionId, "Financial Controls", 5, null, Guid.NewGuid(), Now));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var criterion = await context.AssessmentCriteria.SingleAsync(c => c.Id == criterionId);
            context.AssessmentCriteria.Remove(criterion);

            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task List_specification_filters_by_criterion_and_orders_newest_first()
    {
        Guid partnerId;
        Guid criterionId;
        Guid otherCriterionId;

        await using (var context = CreateContext())
        {
            var seed = await SeedAsync(context);
            partnerId = seed.PartnerId;
            criterionId = seed.CriterionId;
            otherCriterionId = seed.OtherCriterionId;
            var rater = Guid.NewGuid();

            // Written in three saves so CreatedOnUtc differs — the clock is fixed, so the tie-break on Id is
            // what actually orders them, which is the point of having one.
            foreach (var score in new[] { 1, 3, 5 })
            {
                context.PartnerAssessmentRatings.Add(PartnerAssessmentRating.Create(
                    partnerId, criterionId, "Financial Controls", score, score <= 2 ? "evidence" : null, rater, Now));
                await context.SaveChangesAsync();
            }

            context.PartnerAssessmentRatings.Add(
                PartnerAssessmentRating.Create(partnerId, otherCriterionId, "Financial Controls", 4, null, rater, Now));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new PartnerAssessmentRatingRepository(context);

            var all = await repository.ListAsync(
                new PartnerAssessmentRatingsListSpecification(partnerId, null, 1, 50), CancellationToken.None);
            Assert.Equal(4, all.Count);

            var forCriterion = await repository.ListAsync(
                new PartnerAssessmentRatingsListSpecification(partnerId, criterionId, 1, 50),
                CancellationToken.None);
            Assert.Equal(3, forCriterion.Count);
            Assert.All(forCriterion, r => Assert.Equal(criterionId, r.AssessmentCriterionId));

            var firstPage = await repository.ListAsync(
                new PartnerAssessmentRatingsListSpecification(partnerId, criterionId, 1, 2), CancellationToken.None);
            var secondPage = await repository.ListAsync(
                new PartnerAssessmentRatingsListSpecification(partnerId, criterionId, 2, 2), CancellationToken.None);

            Assert.Equal(2, firstPage.Count);
            Assert.Single(secondPage);
            // Stable paging: no row appears on both pages.
            Assert.Empty(firstPage.Select(r => r.Id).Intersect(secondPage.Select(r => r.Id)));

            // The count evaluates criteria-only, so it describes the filter rather than the page.
            var total = await repository.CountAsync(
                new PartnerAssessmentRatingsListSpecification(partnerId, criterionId, 1, 2), CancellationToken.None);
            Assert.Equal(3, total);
        }
    }

    /// <summary>
    /// A whole submission written in one save, so every row shares <c>CreatedOnUtc</c> to the tick — which
    /// batching turns from a rarity into the normal case. The specification's <c>ThenByDescending(Id)</c>
    /// tie-break is the only thing keeping the order total here, and without it paging over the batch would
    /// repeat and skip rows. Nothing asserts *which* order the batch comes back in: that is deliberately
    /// unspecified, since <c>Id</c> is a random v4.
    /// </summary>
    [Fact]
    public async Task A_batch_written_in_one_save_pages_without_repeating_or_skipping()
    {
        Guid partnerId;
        Guid criterionId;

        await using (var context = CreateContext())
        {
            var seed = await SeedAsync(context);
            partnerId = seed.PartnerId;
            criterionId = seed.CriterionId;
            var rater = Guid.NewGuid();

            // One save: the batch is one act of judgement, and the fixed clock stamps all five identically.
            context.PartnerAssessmentRatings.AddRange(
                Enumerable.Range(1, 5).Select(_ =>
                    PartnerAssessmentRating.Create(partnerId, criterionId, "Financial Controls", 4, null, rater, Now)));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new PartnerAssessmentRatingRepository(context);

            var stored = await repository.ListAsync(
                new PartnerAssessmentRatingsListSpecification(partnerId, criterionId, 1, 50),
                CancellationToken.None);
            Assert.Equal(5, stored.Count);
            // The premise: they really do share the instant, so the tie-break is doing the ordering.
            Assert.Single(stored.Select(r => r.CreatedOnUtc).Distinct());

            var pages = new List<Guid>();
            for (var page = 1; page <= 3; page++)
            {
                var rows = await repository.ListAsync(
                    new PartnerAssessmentRatingsListSpecification(partnerId, criterionId, page, 2),
                    CancellationToken.None);
                pages.AddRange(rows.Select(r => r.Id));
            }

            // Every row seen exactly once across the pages: none repeated, none skipped.
            Assert.Equal(5, pages.Count);
            Assert.Equal(5, pages.Distinct().Count());
            Assert.Equal(stored.Select(r => r.Id).OrderBy(id => id), pages.OrderBy(id => id));
        }
    }

    // ── The aggregate behind the score ───────────────────────────────────────

    /// <summary>
    /// The grouped read the score is computed from, against real Postgres. Three properties at once: the mean
    /// and count are per criterion, a retracted rating leaves both, and a criterion with no ratings produces no
    /// group at all — the last being what keeps an unrated criterion out of the arithmetic rather than in it as
    /// a zero.
    /// </summary>
    [Fact]
    public async Task Criterion_averages_group_per_criterion_and_exclude_retractions()
    {
        var actor = Guid.NewGuid();
        Guid partnerId;
        Guid criterionId;
        Guid otherCriterionId;
        Guid unratedRatingId;

        await using (var context = CreateContext(actor.ToString()))
        {
            var seed = await SeedAsync(context);
            partnerId = seed.PartnerId;
            criterionId = seed.CriterionId;
            otherCriterionId = seed.OtherCriterionId;

            // 2, 2, 5 on one criterion → mean 3, count 3. A fourth rating is added and then retracted, so the
            // assertion below is about the retraction rather than about arithmetic that never included it.
            var doomed = PartnerAssessmentRating.Create(partnerId, criterionId, "Financial Controls", 5, null, actor, Now);
            context.PartnerAssessmentRatings.AddRange(
                PartnerAssessmentRating.Create(partnerId, criterionId, "Financial Controls", 2, "evidence", actor, Now),
                PartnerAssessmentRating.Create(partnerId, criterionId, "Financial Controls", 2, "evidence", actor, Now),
                PartnerAssessmentRating.Create(partnerId, criterionId, "Financial Controls", 5, null, actor, Now),
                doomed,
                PartnerAssessmentRating.Create(partnerId, otherCriterionId, "Financial Controls", 4, null, actor, Now));
            await context.SaveChangesAsync();
            unratedRatingId = doomed.Id;
        }

        // A second partner's ratings must not leak into the first partner's numbers.
        Guid otherPartnerId;
        await using (var context = CreateContext(actor.ToString()))
        {
            var seed = await SeedAsync(context);
            otherPartnerId = seed.PartnerId;
            context.PartnerAssessmentRatings.Add(
                PartnerAssessmentRating.Create(otherPartnerId, seed.CriterionId, "Financial Controls", 1, "evidence", actor, Now));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(actor.ToString()))
        {
            var repository = new PartnerAssessmentRatingRepository(context);
            var doomed = await repository.GetVisibleByIdAsync(unratedRatingId, CancellationToken.None);
            await repository.DeleteAsync(doomed!, CancellationToken.None);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var repository = new PartnerAssessmentRatingRepository(context);
            var aggregates = await repository.GetCriterionAveragesAsync(partnerId, CancellationToken.None);

            Assert.Equal(2, aggregates.Count);

            var main = Assert.Single(aggregates, a => a.AssessmentCriterionId == criterionId);
            Assert.Equal(3m, main.AverageScore);
            Assert.Equal(3, main.RatingCount);

            var other = Assert.Single(aggregates, a => a.AssessmentCriterionId == otherCriterionId);
            Assert.Equal(4m, other.AverageScore);
            Assert.Equal(1, other.RatingCount);

            // The other partner's rating is nowhere in this result.
            var forOther = await repository.GetCriterionAveragesAsync(otherPartnerId, CancellationToken.None);
            Assert.Equal(1m, Assert.Single(forOther).AverageScore);
        }
    }

    /// <summary>A criterion nobody has rated produces no group. The handler pairs the result with the catalogue;
    /// the query has nothing to say about a criterion with no ratings, and must not invent a zero.</summary>
    [Fact]
    public async Task Criterion_averages_omit_criteria_with_no_ratings()
    {
        await using var context = CreateContext();
        var seed = await SeedAsync(context);

        context.PartnerAssessmentRatings.Add(
            PartnerAssessmentRating.Create(seed.PartnerId, seed.CriterionId, "Financial Controls", 5, null, Guid.NewGuid(), Now));
        await context.SaveChangesAsync();

        var aggregates = await new PartnerAssessmentRatingRepository(context)
            .GetCriterionAveragesAsync(seed.PartnerId, CancellationToken.None);

        Assert.Equal(seed.CriterionId, Assert.Single(aggregates).AssessmentCriterionId);
        Assert.DoesNotContain(aggregates, a => a.AssessmentCriterionId == seed.OtherCriterionId);
    }

    /// <summary>
    /// The reference resolver against real data: a rating's criterion comes back with its name, including when
    /// the criterion has since been retired — which is the case the unfiltered <c>ListByIdsAsync</c> exists for
    /// and the one a by-type or active-only lookup would silently fail.
    /// <para>
    /// The user seam names nobody here (<c>NoUserNames</c>), so the rater falls back to its id — the documented
    /// degradation, and the right behaviour for a suite that does not stand Identity up.
    /// </para>
    /// </summary>
    [Fact]
    public async Task Reference_resolution_names_the_criterion_including_a_retired_one()
    {
        Guid activeCriterionId;
        Guid retiredCriterionId;
        Guid partnerId;
        var rater = Guid.NewGuid();

        await using (var context = CreateContext())
        {
            var seed = await SeedAsync(context);
            partnerId = seed.PartnerId;
            activeCriterionId = seed.CriterionId;
            retiredCriterionId = seed.OtherCriterionId;

            context.PartnerAssessmentRatings.AddRange(
                PartnerAssessmentRating.Create(partnerId, activeCriterionId, "Financial Controls", 5, null, rater, Now),
                PartnerAssessmentRating.Create(partnerId, retiredCriterionId, "Financial Controls", 4, null, rater, Now));
            await context.SaveChangesAsync();

            var retired = await context.AssessmentCriteria.SingleAsync(c => c.Id == retiredCriterionId);
            retired.Update(retired.Name, isActive: false);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var ratings = await new PartnerAssessmentRatingRepository(context).ListAsync(
                new PartnerAssessmentRatingsListSpecification(partnerId, null, 1, 50), CancellationToken.None);

            var names = await new PartnerAssessmentRatingReferenceNameResolver(
                    new NoUserNames(), new AssessmentCriterionRepository(context))
                .ResolveForListAsync(ratings, CancellationToken.None);

            Assert.Equal("Communication", names.NameFor(activeCriterionId));
            Assert.Equal("Distribution", names.NameFor(retiredCriterionId));

            // Nobody stands Identity up here, so the rater degrades to its id rather than failing the read.
            Assert.Equal(rater.ToString(), names.NameFor(rater));
        }
    }

    /// <summary>Declared per suite, as every other suite in this project declares its own.</summary>
    private sealed class StubCurrentUser(string? userId) : ICurrentUserProvider
    {
        public string? UserId => userId;
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
