using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.Specifications;
using Talim.Erp.Srm.Domain.Common;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Specifications;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Specifications;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Specifications;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Specifications;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// The cross-parent read's shape, evaluated in memory.
/// <para>
/// Split in two on purpose. The <strong>filter semantics</strong> are one code path — <c>ActivityFeedFilter</c>
/// applies them for all five logs — so testing them once tests them everywhere; repeating the same five
/// assertions would only assert that the shared method is still shared. The <strong>ordering and the bound</strong>
/// are written per specification, so those are asserted once per log, which is where a copy-pasted file could
/// actually diverge.
/// </para>
/// <para>
/// The actor filter's positive case cannot be shown here: <c>CreatedBy</c> is stamped by the persistence
/// interceptor and is null on an in-memory aggregate. What this file can show is that asking for an actor
/// excludes rows carrying no stamp; that it selects the right rows when stamps exist is
/// <c>ActivityLogFeedPersistenceTests</c>'s job, against a database that writes them.
/// </para>
/// </summary>
public class ActivityFeedSpecificationTests
{
    private static readonly DateTimeOffset Base = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static PartnerActivityLog Log(string action, int hourOffset) =>
        PartnerActivityLog.Create(Guid.NewGuid(), action, action, Base.AddHours(hourOffset));

    private static List<PartnerActivityLog> Evaluate(ActivityFeedFilter filter, int take, params PartnerActivityLog[] source) =>
        new PartnerActivityFeedSpecification(filter, take).Evaluate(source).ToList();

    // ── Filter semantics: one code path, asserted once ───────────────────────

    [Fact]
    public void AnAbsentFilterNarrowsNothing()
    {
        var result = Evaluate(ActivityFeedFilter.None, 20, Log("Created", 0), Log("Activated", 1));

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void TheWindowBoundsBothEnds()
    {
        var result = Evaluate(
            new ActivityFeedFilter(From: Base.AddHours(1), To: Base.AddHours(3)), 20,
            Log("TooEarly", 0), Log("AtFrom", 1), Log("Inside", 2), Log("AtTo", 3), Log("TooLate", 4));

        // Both bounds inclusive.
        Assert.Equal(["AtTo", "Inside", "AtFrom"], result.Select(l => l.Action));
    }

    [Fact]
    public void OnlyTheLowerBoundNarrowsWhenOnlyItIsGiven()
    {
        var result = Evaluate(
            new ActivityFeedFilter(From: Base.AddHours(2)), 20,
            Log("Old", 0), Log("New", 3));

        Assert.Equal("New", Assert.Single(result).Action);
    }

    [Fact]
    public void TheActionFilterMatchesExactly()
    {
        var result = Evaluate(
            new ActivityFeedFilter(Action: "ProfileUpdated"), 20,
            Log("Created", 0), Log("ProfileUpdated", 1), Log("ComplianceUpdated", 2));

        Assert.Equal("ProfileUpdated", Assert.Single(result).Action);
    }

    /// <summary>A blank action box on a form means "no filter", not "match rows whose action is empty" — of
    /// which there are none, the column being required.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankActionNarrowsNothing(string action)
    {
        var result = Evaluate(new ActivityFeedFilter(Action: action), 20, Log("Created", 0), Log("Activated", 1));

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void TheActionFilterIsTrimmed()
    {
        var result = Evaluate(
            new ActivityFeedFilter(Action: "  ProfileUpdated  "), 20,
            Log("Created", 0), Log("ProfileUpdated", 1));

        Assert.Equal("ProfileUpdated", Assert.Single(result).Action);
    }

    /// <summary>An unstamped row is not somebody's row. Asking for an actor excludes it.</summary>
    [Fact]
    public void AskingForAnActorExcludesUnstampedRows()
    {
        var result = Evaluate(
            new ActivityFeedFilter(ActorUserId: Guid.NewGuid()), 20,
            Log("Created", 0), Log("Activated", 1));

        Assert.Empty(result);
    }

    [Fact]
    public void FiltersCombine()
    {
        var result = Evaluate(
            new ActivityFeedFilter(From: Base.AddHours(1), To: Base.AddHours(3), Action: "Created"), 20,
            Log("Created", 0), Log("Created", 2), Log("Activated", 2), Log("Created", 5));

        var row = Assert.Single(result);
        Assert.Equal("Created", row.Action);
        Assert.Equal(Base.AddHours(2), row.OccurredOnUtc);
    }

    /// <summary>Narrowing happens before the bound. Filtering a bounded fetch would answer "the most recent N
    /// rows, of which some match" — so recent non-matching rows would hide older matching ones.</summary>
    [Fact]
    public void FilteringHappensBeforeTheBound()
    {
        PartnerActivityLog[] source =
        [
            .. Enumerable.Range(0, 20).Select(i => Log("Activated", 10 + i)),
            Log("Created", 0),
        ];

        var result = Evaluate(new ActivityFeedFilter(Action: "Created"), take: 5, source);

        Assert.Equal("Created", Assert.Single(result).Action);
    }

    // ── The criteria-only overload ───────────────────────────────────────────

    /// <summary>The overload the count uses carries no bound, so the count's independence from the bound is
    /// structural rather than a reliance on the evaluator ignoring one.</summary>
    [Fact]
    public void TheCriteriaOnlyOverloadCarriesNoBound()
    {
        PartnerActivityLog[] source = [.. Enumerable.Range(0, 50).Select(i => Log("Created", i))];

        var counted = new PartnerActivityFeedSpecification(ActivityFeedFilter.None).Evaluate(source).ToList();

        Assert.Equal(50, counted.Count);
    }

    [Fact]
    public void TheCriteriaOnlyOverloadStillNarrows()
    {
        var counted = new PartnerActivityFeedSpecification(new ActivityFeedFilter(Action: "Created"))
            .Evaluate([Log("Created", 0), Log("Activated", 1)])
            .ToList();

        Assert.Single(counted);
    }

    // ── Ordering and the bound: written per specification, asserted per log ──

    [Fact]
    public void PartnerOrdersNewestFirstAndHonoursTheBound()
    {
        var result = Evaluate(ActivityFeedFilter.None, take: 2, Log("A", 0), Log("B", 2), Log("C", 1));

        Assert.Equal(["B", "C"], result.Select(l => l.Action));
    }

    [Fact]
    public void ContactOrdersNewestFirstAndHonoursTheBound()
    {
        ContactActivityLog[] source =
        [
            ContactActivityLog.Create(Guid.NewGuid(), "A", "A", Base),
            ContactActivityLog.Create(Guid.NewGuid(), "B", "B", Base.AddHours(2)),
            ContactActivityLog.Create(Guid.NewGuid(), "C", "C", Base.AddHours(1)),
        ];

        var result = new ContactActivityFeedSpecification(ActivityFeedFilter.None, 2).Evaluate(source).ToList();

        Assert.Equal(["B", "C"], result.Select(l => l.Action));
    }

    [Fact]
    public void CampaignOrdersNewestFirstAndHonoursTheBound()
    {
        CampaignActivityLog[] source =
        [
            CampaignActivityLog.Create(Guid.NewGuid(), "A", "A", Base),
            CampaignActivityLog.Create(Guid.NewGuid(), "B", "B", Base.AddHours(2)),
            CampaignActivityLog.Create(Guid.NewGuid(), "C", "C", Base.AddHours(1)),
        ];

        var result = new CampaignActivityFeedSpecification(ActivityFeedFilter.None, 2).Evaluate(source).ToList();

        Assert.Equal(["B", "C"], result.Select(l => l.Action));
    }

    [Fact]
    public void ProjectOrdersNewestFirstAndHonoursTheBound()
    {
        ProjectActivityLog[] source =
        [
            ProjectActivityLog.Create(Guid.NewGuid(), "A", "A", Base),
            ProjectActivityLog.Create(Guid.NewGuid(), "B", "B", Base.AddHours(2)),
            ProjectActivityLog.Create(Guid.NewGuid(), "C", "C", Base.AddHours(1)),
        ];

        var result = new ProjectActivityFeedSpecification(ActivityFeedFilter.None, 2).Evaluate(source).ToList();

        Assert.Equal(["B", "C"], result.Select(l => l.Action));
    }

    [Fact]
    public void TaskOrdersNewestFirstAndHonoursTheBound()
    {
        TaskActivityLog[] source =
        [
            TaskActivityLog.Create(Guid.NewGuid(), "A", "A", Base),
            TaskActivityLog.Create(Guid.NewGuid(), "B", "B", Base.AddHours(2)),
            TaskActivityLog.Create(Guid.NewGuid(), "C", "C", Base.AddHours(1)),
        ];

        var result = new TaskActivityFeedSpecification(ActivityFeedFilter.None, 2).Evaluate(source).ToList();

        Assert.Equal(["B", "C"], result.Select(l => l.Action));
    }

    /// <summary>The tiebreak, on the worst case an activity log has: rows written in one transaction carry an
    /// identical <c>OccurredOnUtc</c>. Without it their order is undefined and a merged, offset-paged feed can
    /// show one row twice while another never appears.</summary>
    [Fact]
    public void RowsSharingATimestampAreOrderedByIdDescending()
    {
        PartnerActivityLog[] source = [.. Enumerable.Range(0, 10).Select(_ => Log("Created", 0))];

        var result = Evaluate(ActivityFeedFilter.None, 10, source);

        Assert.Equal(source.Select(l => l.Id).OrderByDescending(id => id), result.Select(l => l.Id));
    }
}
