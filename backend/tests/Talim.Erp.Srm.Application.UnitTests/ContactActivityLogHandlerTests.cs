using Moq;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Contacts.Events;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Events;

namespace Talim.Erp.Srm.Application.UnitTests;

// Each Contact domain-event handler appends exactly one activity-log row with the right action and the event's
// timestamp. The repository is mocked; AddAsync is captured.
public class ContactActivityLogHandlerTests
{
    private static readonly DateTimeOffset Occurred = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _contactId = Guid.NewGuid();
    private readonly Mock<IContactActivityLogRepository> _repository = new();
    private ContactActivityLog? _written;

    public ContactActivityLogHandlerTests()
    {
        _repository
            .Setup(r => r.AddAsync(It.IsAny<ContactActivityLog>(), It.IsAny<CancellationToken>()))
            .Callback<ContactActivityLog, CancellationToken>((log, _) => _written = log)
            .ReturnsAsync((ContactActivityLog log, CancellationToken _) => log);
    }

    private void AssertWritten(string action)
    {
        _repository.Verify(r => r.AddAsync(It.IsAny<ContactActivityLog>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.NotNull(_written);
        Assert.Equal(_contactId, _written!.ContactId);
        Assert.Equal(action, _written.Action);
        Assert.Equal(Occurred, _written.OccurredOnUtc);
    }

    [Fact]
    public async Task Created_WritesCreatedRow()
    {
        await new ContactCreatedDomainEventHandler(_repository.Object)
            .Handle(new ContactCreatedDomainEvent(_contactId, "Amina", Occurred), CancellationToken.None);
        AssertWritten("Created");
    }

    [Fact]
    public async Task Activated_WritesActivatedRow()
    {
        await new ContactActivatedDomainEventHandler(_repository.Object)
            .Handle(new ContactActivatedDomainEvent(_contactId, Occurred), CancellationToken.None);
        AssertWritten("Activated");
    }

    [Fact]
    public async Task Deactivated_WritesDeactivatedRow()
    {
        await new ContactDeactivatedDomainEventHandler(_repository.Object)
            .Handle(new ContactDeactivatedDomainEvent(_contactId, Occurred), CancellationToken.None);
        AssertWritten("Deactivated");
    }

    [Fact]
    public async Task LinkChanged_WithPartner_WritesLinkedRow_WithPartnerId()
    {
        var partnerId = Guid.NewGuid();
        await new ContactPartnerLinkChangedDomainEventHandler(_repository.Object)
            .Handle(new ContactPartnerLinkChangedDomainEvent(_contactId, partnerId, Occurred), CancellationToken.None);
        AssertWritten("LinkedToPartner");
        Assert.Contains(partnerId.ToString(), _written!.Description);
    }

    [Fact]
    public async Task LinkChanged_WithNull_WritesUnlinkedRow()
    {
        await new ContactPartnerLinkChangedDomainEventHandler(_repository.Object)
            .Handle(new ContactPartnerLinkChangedDomainEvent(_contactId, null, Occurred), CancellationToken.None);
        AssertWritten("UnlinkedFromPartner");
    }
}
