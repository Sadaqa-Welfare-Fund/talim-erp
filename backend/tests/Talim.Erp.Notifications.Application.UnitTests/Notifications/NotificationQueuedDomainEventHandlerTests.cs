using Talim.Erp.Notifications.Application.Features.Notifications.Events;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.Notifications.Domain.Events;
using Talim.Erp.Notifications.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Talim.Erp.Notifications.Application.UnitTests.Notifications;

public class NotificationQueuedDomainEventHandlerTests
{
    [Fact]
    public async Task Handle_WritesDebugLogWithNotificationDetails()
    {
        var loggerMock = new Mock<ILogger<NotificationQueuedDomainEventHandler>>();
        var handler = new NotificationQueuedDomainEventHandler(loggerMock.Object);

        var notificationId = Guid.NewGuid();
        var domainEvent = new NotificationQueuedDomainEvent(notificationId, "user-123", "Email", DateTimeOffset.UtcNow);

        await handler.Handle(domainEvent, CancellationToken.None);

        loggerMock.Verify(
            logger => logger.Log(
                LogLevel.Debug,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((state, _) => state.ToString()!.Contains(notificationId.ToString(), StringComparison.Ordinal)),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }
}


