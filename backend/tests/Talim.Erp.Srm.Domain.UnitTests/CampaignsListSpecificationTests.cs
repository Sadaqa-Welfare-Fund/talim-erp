using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Campaigns.Specifications;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using CampaignAggregate = Talim.Erp.Srm.Domain.Campaigns.Aggregates.Campaign;

namespace Talim.Erp.Srm.Domain.UnitTests;

// The date window matches by overlap, and both of its bounds are named in days. The overlap semantics were
// already pinned; what was not, and what these cover, is that a day named as a bound means the whole of that
// day. The ordering cases sit here for the same reason: campaign names carry no uniqueness constraint, so the
// list's own sort key cannot decide the order of two rows on its own.
//
// Evaluated in memory: this proves the filter's meaning, not its SQL translation.
public class CampaignsListSpecificationTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 1, 0, 0, 0, TimeSpan.Zero);

    private static CampaignAggregate Campaign(string name, DateTimeOffset start, DateTimeOffset end) =>
        CampaignAggregate.Create(name, Now, Guid.NewGuid(), CampaignPeriod.Create(start, end));

    private static List<CampaignAggregate> Apply(CampaignsListSpecification spec, params CampaignAggregate[] source) =>
        spec.Evaluate(source).ToList();

    private static CampaignsListSpecification Spec(
        DateOnly? from = null,
        DateOnly? to = null,
        int pageNumber = 1,
        int pageSize = 50) =>
        new(null, null, null, from, to, includeArchived: false, pageNumber, pageSize);

    private static DateTimeOffset At(int year, int month, int day, int hour) =>
        new(year, month, day, hour, 0, 0, TimeSpan.Zero);

    // ── The date window covers whole days ─────────────────────────────────────

    // The `to` bound tests the start date. Against the old `StartDate <= to` a campaign starting at any hour
    // after midnight on the bound's own day was excluded — which is almost every campaign the caller meant.
    [Fact]
    public void ToBound_IncludesCampaignsStartingLaterOnItsOwnDay()
    {
        var startsThatEvening = Campaign("Evening", At(2026, 7, 29, 18), At(2026, 12, 1, 0));
        var startsNextDay = Campaign("NextDay", At(2026, 7, 30, 0), At(2026, 12, 1, 0));

        var result = Apply(Spec(to: new DateOnly(2026, 7, 29)), startsThatEvening, startsNextDay);

        Assert.Equal("Evening", Assert.Single(result).Name);
    }

    // The lower bound tests the end date and covers its own day from the first instant, so a campaign that
    // ended early on the `from` day still overlaps the window.
    [Fact]
    public void FromBound_IncludesCampaignsEndingEarlyOnItsOwnDay()
    {
        var endedThatMorning = Campaign("Morning", At(2026, 1, 1, 0), At(2026, 7, 29, 1));
        var endedDayBefore = Campaign("DayBefore", At(2026, 1, 1, 0), At(2026, 7, 28, 23));

        var result = Apply(Spec(from: new DateOnly(2026, 7, 29)), endedThatMorning, endedDayBefore);

        Assert.Equal("Morning", Assert.Single(result).Name);
    }

    [Fact]
    public void SingleDayWindow_MatchesACampaignSpanningThatDay()
    {
        var spanning = Campaign("Spanning", At(2026, 1, 1, 0), At(2026, 12, 1, 0));
        var endedBefore = Campaign("Before", At(2026, 1, 1, 0), At(2026, 7, 28, 12));
        var startsAfter = Campaign("After", At(2026, 7, 30, 0), At(2026, 12, 1, 0));

        var day = new DateOnly(2026, 7, 29);
        var result = Apply(Spec(from: day, to: day), spanning, endedBefore, startsAfter);

        Assert.Equal("Spanning", Assert.Single(result).Name);
    }

    // ── Ordering is total ─────────────────────────────────────────────────────

    // The index on Name is non-unique (CampaignConfiguration.cs:48), so two campaigns may share one. Without
    // the id tiebreak they have no defined relative order and the page they land on is arbitrary.
    [Fact]
    public void Ordering_TiesOnNameAreBrokenById()
    {
        var a = Campaign("Ramadan Appeal", At(2026, 1, 1, 0), At(2026, 12, 1, 0));
        var b = Campaign("Ramadan Appeal", At(2026, 1, 1, 0), At(2026, 12, 1, 0));
        var c = Campaign("Ramadan Appeal", At(2026, 1, 1, 0), At(2026, 12, 1, 0));

        var ordered = Apply(Spec(), a, b, c);

        Assert.Equal(new[] { a, b, c }.OrderBy(x => x.Id).Select(x => x.Id), ordered.Select(x => x.Id));
    }

    // The assertion that would have caught the defect: walk every page of a set whose rows all share the
    // ordering value, and each row must appear exactly once. Under a tying order a row can be returned on two
    // pages while another is returned on none, with both pages the right size and nothing to observe.
    [Fact]
    public void Paging_OverRowsSharingAName_ReturnsEachRowExactlyOnce()
    {
        var campaigns = Enumerable
            .Range(0, 7)
            .Select(_ => Campaign("Ramadan Appeal", At(2026, 1, 1, 0), At(2026, 12, 1, 0)))
            .ToArray();

        const int pageSize = 3;
        var walked = Enumerable
            .Range(1, 3)
            .SelectMany(page => Apply(Spec(pageNumber: page, pageSize: pageSize), campaigns))
            .Select(c => c.Id)
            .ToList();

        Assert.Equal(campaigns.Length, walked.Count);
        Assert.Equal(campaigns.Select(c => c.Id).OrderBy(id => id), walked.OrderBy(id => id));
    }
}
