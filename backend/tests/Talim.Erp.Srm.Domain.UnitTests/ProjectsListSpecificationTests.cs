using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.Specifications;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Domain.UnitTests;

// Evaluated in memory: proves the filter's meaning, not its SQL translation (covered by the repository).
public class ProjectsListSpecificationTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static ProjectAggregate Project(string code, DateTimeOffset start, DateTimeOffset? end) =>
        ProjectAggregate.Create(
            code, code, 2026, 1, Now, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            ProjectPeriod.Create(start, end), ProjectPriority.High, Guid.NewGuid(), 1m);

    private static List<ProjectAggregate> Apply(ProjectsListSpecification spec, params ProjectAggregate[] source) =>
        spec.Evaluate(source).ToList();

    private static ProjectsListSpecification FromSpec(DateOnly from) =>
        new(null, null, null, null, null, null, null, from, null, 1, 50);

    private static ProjectsListSpecification ToSpec(DateOnly to) =>
        new(null, null, null, null, null, null, null, null, to, 1, 50);

    [Fact]
    public void FromFilter_IncludesOngoingProject()
    {
        // An ongoing project (no end) is open-ended, so a `from` lower bound never excludes it.
        var ongoing = Project("ONGOING", new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero), null);
        var pastEnded = Project("PAST", new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero), new(2025, 6, 1, 0, 0, 0, TimeSpan.Zero));
        var futureEnded = Project("FUTURE", new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));

        var result = Apply(FromSpec(new DateOnly(2026, 3, 1)), ongoing, pastEnded, futureEnded);

        Assert.Contains(result, p => p.Code == "ONGOING");
        Assert.Contains(result, p => p.Code == "FUTURE");
        Assert.DoesNotContain(result, p => p.Code == "PAST");
    }

    // The `to` bound tests the start date, and a project starting at any hour of the day named must be inside
    // the window. Against the old `StartDate <= to` a project starting at 18:00 on the bound's own day was
    // excluded — the whole day was, apart from the instant it began.
    [Fact]
    public void ToFilter_IncludesProjectsStartingLaterOnTheBoundsOwnDay()
    {
        var startsThatEvening = Project("EVENING", new(2026, 7, 29, 18, 0, 0, TimeSpan.Zero), null);
        var startsNextDay = Project("NEXTDAY", new(2026, 7, 30, 0, 0, 0, TimeSpan.Zero), null);

        var result = Apply(ToSpec(new DateOnly(2026, 7, 29)), startsThatEvening, startsNextDay);

        Assert.Equal("EVENING", Assert.Single(result).Code);
    }

    // Code is uniquely indexed, so this tiebreak decides nothing — it is asserted anyway because
    // `paged-query-ordering` admits no exception for already-unique keys, and a test that skipped the
    // "redundant" case is how the exception creeps back in.
    [Fact]
    public void Ordering_EndsOnIdEvenThoughCodeIsUnique()
    {
        var b = Project("B", Now, null);
        var a = Project("A", Now, null);

        var ordered = Apply(FromSpec(new DateOnly(2020, 1, 1)), b, a);

        Assert.Equal(["A", "B"], ordered.Select(p => p.Code));
    }
}
