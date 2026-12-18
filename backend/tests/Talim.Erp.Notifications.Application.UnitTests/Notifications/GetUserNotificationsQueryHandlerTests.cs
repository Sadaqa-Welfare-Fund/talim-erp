using Ardalis.Result;
using Ardalis.Specification;
using Talim.Erp.Notifications.Application.Contracts.Persistence;
using Talim.Erp.Notifications.Application.Features.Notifications.Queries.GetUserNotifications;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.Notifications.Domain.ValueObjects;
using Talim.Erp.SharedKernel.Identity;

namespace Talim.Erp.Notifications.Application.UnitTests.Notifications;

/// <summary>
/// The inbox read. These tests changed shape with the query: it used to take a user id, and an endpoint built
/// on that would have served whichever user a client named. The recipient now comes from the request's
/// identity, which is why every test here sets a caller rather than passing one.
/// </summary>
public class GetUserNotificationsQueryHandlerTests
{
    private static readonly Guid Caller = Guid.NewGuid();

    private readonly Mock<INotificationRepository> _repository = new();
    private readonly Mock<ICurrentUserContext> _currentUser = new();

    public GetUserNotificationsQueryHandlerTests()
    {
        _currentUser.SetupGet(c => c.LocalUserId).Returns(Caller);

        _repository
            .Setup(r => r.ListAsync(It.IsAny<ISpecification<Notification>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Notification>());
        _repository
            .Setup(r => r.CountAsync(It.IsAny<ISpecification<Notification>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);
    }

    private GetUserNotificationsQueryHandler Handler() => new(_repository.Object, _currentUser.Object);

    private static Notification InApp(Guid recipient, string? actionUrl = null)
    {
        var notification = Notification.Queue(
            NotificationChannel.InApp,
            NotificationRecipient.Create(recipient.ToString(), "user@example.com", null),
            "Subject",
            "Body",
            null,
            actionUrl is null ? null : $$"""{"ActionUrl":"{{actionUrl}}"}""",
            DateTimeOffset.UtcNow);
        notification.ClearDomainEvents();
        return notification;
    }

    [Fact]
    public async Task Returns_the_page_mapped()
    {
        var notification = InApp(Caller, actionUrl: "/tasks/abc");
        _repository
            .Setup(r => r.ListAsync(It.IsAny<ISpecification<Notification>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([notification]);

        var result = await Handler().Handle(new GetUserNotificationsQuery(), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        var dto = Assert.Single(result.Value.Page.Items);
        Assert.Equal(notification.Id, dto.Id);
        Assert.Equal("Subject", dto.Subject);
        Assert.Null(dto.ReadAt);
        Assert.Equal("/tasks/abc", dto.ActionUrl);
    }

    /// <summary>The count describes the inbox, so it comes from its own criteria-only specification rather
    /// than from the page — a badge that changed when the user turned a page would be describing the page.</summary>
    [Fact]
    public async Task The_unread_count_spans_the_inbox_not_the_page()
    {
        _repository
            .Setup(r => r.ListAsync(It.IsAny<ISpecification<Notification>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([InApp(Caller), InApp(Caller)]);
        _repository
            .Setup(r => r.CountAsync(It.IsAny<ISpecification<Notification>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(7);

        var result = await Handler().Handle(
            new GetUserNotificationsQuery(PageNumber: 1, PageSize: 2), CancellationToken.None);

        Assert.Equal(2, result.Value.Page.Items.Count);
        Assert.Equal(7, result.Value.UnreadCount);
    }

    /// <summary>An authenticated caller the local mirror has not seen yet. A provisioning state rather than a
    /// fault — an error here would make a new user's first login look broken, and an empty inbox is the truth
    /// about how many notifications they have been sent.</summary>
    [Fact]
    public async Task An_unmirrored_caller_reads_an_empty_inbox()
    {
        _currentUser.SetupGet(c => c.LocalUserId).Returns((Guid?)null);

        var result = await Handler().Handle(new GetUserNotificationsQuery(), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Empty(result.Value.Page.Items);
        Assert.Equal(0, result.Value.UnreadCount);
        Assert.Equal(0, result.Value.Page.TotalCount);
    }

    [Fact]
    public async Task An_unmirrored_caller_queries_nothing()
    {
        _currentUser.SetupGet(c => c.LocalUserId).Returns((Guid?)null);

        await Handler().Handle(new GetUserNotificationsQuery(), CancellationToken.None);

        _repository.Verify(
            r => r.ListAsync(It.IsAny<ISpecification<Notification>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task The_requested_page_is_echoed_back()
    {
        var result = await Handler().Handle(
            new GetUserNotificationsQuery(PageNumber: 3, PageSize: 5), CancellationToken.None);

        Assert.Equal(3, result.Value.Page.PageNumber);
        Assert.Equal(5, result.Value.Page.PageSize);
    }
}
