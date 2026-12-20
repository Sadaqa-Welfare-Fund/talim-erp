using Talim.Erp.Srm.Domain.Partners.Aggregates;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class PartnerActivityLogTests
{
    private static readonly DateTimeOffset Occurred = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_SetsFields_FromTheEvent()
    {
        var partnerId = Guid.NewGuid();

        var log = PartnerActivityLog.Create(partnerId, "Suspended", "Partner suspended.", Occurred);

        Assert.NotEqual(Guid.Empty, log.Id);
        Assert.Equal(partnerId, log.PartnerId);
        Assert.Equal("Suspended", log.Action);
        Assert.Equal("Partner suspended.", log.Description);
        // OccurredOnUtc is the supplied event timestamp — the domain read no clock.
        Assert.Equal(Occurred, log.OccurredOnUtc);
    }

    [Fact]
    public void Create_TruncatesOverLongDescription()
    {
        var longText = new string('x', 900);

        var log = PartnerActivityLog.Create(Guid.NewGuid(), "Created", longText, Occurred);

        Assert.Equal(500, log.Description.Length);
    }

    [Fact]
    public void Create_EmptyPartnerId_Rejected()
    {
        Assert.ThrowsAny<ArgumentException>(
            () => PartnerActivityLog.Create(Guid.Empty, "Created", "x", Occurred));
    }

    [Fact]
    public void Create_BlankAction_Rejected()
    {
        Assert.ThrowsAny<ArgumentException>(
            () => PartnerActivityLog.Create(Guid.NewGuid(), "   ", "x", Occurred));
    }
}
