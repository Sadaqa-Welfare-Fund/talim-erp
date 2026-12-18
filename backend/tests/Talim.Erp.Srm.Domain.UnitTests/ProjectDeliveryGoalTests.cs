using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Domain.UnitTests;

// Create validates ten of its fourteen parameters but used to accept any targetQty and beneficiaryCount, as did
// SetDetails. Both app-layer validators already bound them to >= 0, so this is about the factory validating what
// it accepts rather than a reachable defect — and about zero and absent staying distinct, which is why the guard
// is Negative rather than the NegativeOrZero used by the exchange rate beside it.
public class ProjectDeliveryGoalTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly ProjectPeriod Period =
        ProjectPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

    private static ProjectAggregate Create(int? targetQty = null, int? beneficiaryCount = null) =>
        ProjectAggregate.Create(
            "Winter Shelter", "2026-RAM-YEM-01", 2026, 1, Now, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), Period, ProjectPriority.High, Guid.NewGuid(), 1.5m,
            targetQty: targetQty, beneficiaryCount: beneficiaryCount);

    [Fact]
    public void Create_NegativeTargetQty_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(targetQty: -1));

    [Fact]
    public void Create_NegativeBeneficiaryCount_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(beneficiaryCount: -1));

    [Fact]
    public void SetDetails_NegativeGoals_Throw_AndLeaveThePreviousValues()
    {
        var p = Create(targetQty: 10, beneficiaryCount: 20);

        Assert.Throws<ArgumentOutOfRangeException>(() => p.SetDetails(
            "Winter Shelter", ProjectPriority.High, Guid.NewGuid(), null, null, null, -1, 20, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => p.SetDetails(
            "Winter Shelter", ProjectPriority.High, Guid.NewGuid(), null, null, null, 10, -1, Now));

        Assert.Equal(10, p.TargetQty);
        Assert.Equal(20, p.BeneficiaryCount);
    }

    // Zero is a meaningful goal and both validators publish it as valid; a NegativeOrZero guard here would
    // reject input the app layer accepts.
    [Fact]
    public void Zero_IsAccepted_AndDistinctFromAbsent()
    {
        var zero = Create(targetQty: 0, beneficiaryCount: 0);
        var absent = Create();

        Assert.Equal(0, zero.TargetQty);
        Assert.Equal(0, zero.BeneficiaryCount);
        Assert.Null(absent.TargetQty);
        Assert.Null(absent.BeneficiaryCount);
    }

    [Fact]
    public void SetDetails_ZeroAndNull_AreAccepted()
    {
        var p = Create(targetQty: 10, beneficiaryCount: 20);

        p.SetDetails("Winter Shelter", ProjectPriority.High, Guid.NewGuid(), null, null, null, 0, null, Now);

        Assert.Equal(0, p.TargetQty);
        Assert.Null(p.BeneficiaryCount);
    }
}
