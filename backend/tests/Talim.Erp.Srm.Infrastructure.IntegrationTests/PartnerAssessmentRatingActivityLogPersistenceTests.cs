using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Interceptors;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Events;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Events;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// A rating's activity-log row against real Postgres. What is worth proving here is not the row's shape — the
/// partner log already has that covered — but that the row and the rating land together: the repositories only
/// stage, so a single <c>SaveChangesAsync</c> stands in for the one <c>TransactionBehavior</c> performs, and
/// both writes either arrive or neither does.
/// <para>
/// The contexts attach the SharedKernel interceptors explicitly, as the rating persistence suite does. Without
/// them <c>Remove()</c> would issue a real DELETE and the retraction case would prove nothing.
/// </para>
/// </summary>
public sealed class PartnerAssessmentRatingActivityLogPersistenceTests : IAsyncLifetime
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

    private SrmDbContext CreateContext(string? actingUserId = null)
    {
        var user = new StubCurrentUser(actingUserId);
        var clock = new FixedClock(Now);

        return new SrmDbContext(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql(_db.GetConnectionString())
            .AddInterceptors(new SoftDeleteInterceptor(user, clock), new AuditableEntityInterceptor(user, clock))
            .Options);
    }

    private sealed record Seed(Guid PartnerId, Guid CriterionId);

    private static async Task<Seed> SeedAsync(SrmDbContext context)
    {
        var country = Country.Create($"Kenya-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var city = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var type = PartnerType.Create($"NGO-{Guid.NewGuid():N}");
        context.Countries.Add(country);
        context.Cities.Add(city);
        context.PartnerTypes.Add(type);
        await context.SaveChangesAsync();

        var partner = PartnerTestData.ValidPartner(country.Id, city.Id, type.Id, $"Acme-{Guid.NewGuid():N}");
        var criterion = AssessmentCriterion.Create(type.Id, "Financial Controls");
        context.Partners.Add(partner);
        context.AssessmentCriteria.Add(criterion);
        await context.SaveChangesAsync();

        return new Seed(partner.Id, criterion.Id);
    }

    /// <summary>Recording stages the rating and the log row on the same context; one save commits both.</summary>
    [Fact]
    public async Task Recording_commits_the_rating_and_its_log_row_together()
    {
        var actor = Guid.NewGuid();

        await using var context = CreateContext(actor.ToString());
        var seed = await SeedAsync(context);

        var rating = PartnerAssessmentRating.Create(
            seed.PartnerId, seed.CriterionId, "Financial Controls", 4, null, actor, Now);

        await new PartnerAssessmentRatingRepository(context).AddAsync(rating, CancellationToken.None);

        var recorded = rating.DomainEvents.OfType<PartnerAssessmentRatingRecordedDomainEvent>().Single();
        await new PartnerAssessmentRatingRecordedActivityLogHandler(new PartnerActivityLogRepository(context))
            .Handle(recorded, CancellationToken.None);

        // The repositories' SaveChangesAsync is a no-op — TransactionBehavior owns the real save in production,
        // and this stands in for it.
        await context.SaveChangesAsync();

        Assert.Single(await context.PartnerAssessmentRatings.Where(r => r.PartnerId == seed.PartnerId).ToListAsync());

        var row = Assert.Single(
            await context.PartnerActivityLogs.Where(l => l.PartnerId == seed.PartnerId).ToListAsync());

        Assert.Equal("AssessmentRatingRecorded", row.Action);
        Assert.Equal("Rated 'Financial Controls' 4/5.", row.Description);
        Assert.Equal(Now, row.OccurredOnUtc);
        Assert.Equal(actor.ToString(), row.CreatedBy);
    }

    /// <summary>Retraction stages a soft delete and the log row on the same context; one save commits both, and
    /// the rating leaves every read while the record of its withdrawal stays.</summary>
    [Fact]
    public async Task Retracting_commits_the_soft_delete_and_its_log_row_together()
    {
        var actor = Guid.NewGuid();
        Guid partnerId;
        Guid ratingId;

        await using (var context = CreateContext(actor.ToString()))
        {
            var seed = await SeedAsync(context);
            partnerId = seed.PartnerId;

            var rating = PartnerAssessmentRating.Create(
                seed.PartnerId, seed.CriterionId, "Financial Controls", 4, null, actor, Now);
            context.PartnerAssessmentRatings.Add(rating);
            await context.SaveChangesAsync();
            ratingId = rating.Id;
        }

        await using (var context = CreateContext(actor.ToString()))
        {
            var ratings = new PartnerAssessmentRatingRepository(context);
            var rating = await ratings.GetVisibleByIdAsync(ratingId, CancellationToken.None);

            rating!.Retract(Now, "Financial Controls");
            await ratings.DeleteAsync(rating, CancellationToken.None);

            var retracted = rating.DomainEvents.OfType<PartnerAssessmentRatingRetractedDomainEvent>().Single();
            await new PartnerAssessmentRatingRetractedActivityLogHandler(new PartnerActivityLogRepository(context))
                .Handle(retracted, CancellationToken.None);

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            Assert.Empty(await context.PartnerAssessmentRatings.Where(r => r.PartnerId == partnerId).ToListAsync());

            var row = Assert.Single(
                await context.PartnerActivityLogs.Where(l => l.PartnerId == partnerId).ToListAsync());

            Assert.Equal("AssessmentRatingRetracted", row.Action);
            Assert.Equal("Retracted rating of 'Financial Controls' (was 4/5).", row.Description);
        }
    }

    /// <summary>
    /// The criterion's name is a snapshot, not a reference. Renaming the criterion afterwards leaves the row
    /// saying what was true when the rating was recorded — which is the whole difference between an audit trail
    /// and a report.
    /// </summary>
    [Fact]
    public async Task Renaming_the_criterion_does_not_rewrite_an_existing_row()
    {
        var actor = Guid.NewGuid();
        Guid partnerId;
        Guid criterionId;

        await using (var context = CreateContext(actor.ToString()))
        {
            var seed = await SeedAsync(context);
            partnerId = seed.PartnerId;
            criterionId = seed.CriterionId;

            await new PartnerAssessmentRatingRecordedActivityLogHandler(new PartnerActivityLogRepository(context))
                .Handle(
                    new PartnerAssessmentRatingRecordedDomainEvent(
                        seed.PartnerId, seed.CriterionId, "Financial Controls", 4, Now),
                    CancellationToken.None);

            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext(actor.ToString()))
        {
            var criterion = await context.AssessmentCriteria.SingleAsync(c => c.Id == criterionId);
            criterion.Update("Financial Governance", isActive: true);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var row = Assert.Single(
                await context.PartnerActivityLogs.Where(l => l.PartnerId == partnerId).ToListAsync());

            Assert.Equal("Rated 'Financial Controls' 4/5.", row.Description);
            Assert.DoesNotContain("Financial Governance", row.Description, StringComparison.Ordinal);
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
