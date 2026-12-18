using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Specifications;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class PartnerActivityByPartnerIdSpecificationTests
{
    private static readonly DateTimeOffset Base = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static PartnerActivityLog Log(Guid partnerId, string action, int hourOffset) =>
        PartnerActivityLog.Create(partnerId, action, action, Base.AddHours(hourOffset));

    [Fact]
    public void OrdersNewestFirst_ScopedToThePartner()
    {
        var partner = Guid.NewGuid();
        var other = Guid.NewGuid();

        var source = new[]
        {
            Log(partner, "Created", 0),
            Log(partner, "Activated", 2),
            Log(partner, "Suspended", 1),
            Log(other, "Created", 3), // different partner — must be excluded
        };

        var result = new PartnerActivityByPartnerIdSpecification(partner, pageNumber: 1, pageSize: 20)
            .Evaluate(source)
            .ToList();

        // Only the partner's rows, newest OccurredOnUtc first.
        Assert.Equal(["Activated", "Suspended", "Created"], result.Select(l => l.Action));
    }

    [Fact]
    public void PageWindow_IsApplied()
    {
        var partner = Guid.NewGuid();
        var source = Enumerable.Range(0, 5).Select(i => Log(partner, $"A{i}", i)).ToArray();

        var page = new PartnerActivityByPartnerIdSpecification(partner, pageNumber: 1, pageSize: 2)
            .Evaluate(source)
            .ToList();

        // Newest two: hour 4 then hour 3.
        Assert.Equal(["A4", "A3"], page.Select(l => l.Action));
    }
}
