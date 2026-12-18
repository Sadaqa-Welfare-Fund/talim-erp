using Talim.Erp.ApiContracts.Common;

namespace Talim.Erp.ApiContracts.Notifications.Responses;

/// <summary>
/// One row of the caller's inbox.
///
/// <para>
/// <c>ReadAt</c> is a timestamp rather than an <c>isRead</c> boolean: a client derives "unread" from a
/// timestamp and cannot derive "read three days ago" from a bool.
/// </para>
///
/// <para>
/// There is no recipient — the caller is the recipient — and no dispatch status.
/// <c>Pending</c>/<c>Dispatched</c>/<c>Delivered</c>/<c>Failed</c> describe how far the dispatcher has got,
/// not the user's mail, and exposing it invites a client to filter on it and hide a notification that is
/// merely one poll interval old. A queued notification is in the inbox before it is pushed, deliberately;
/// only a cancelled one is absent.
/// </para>
/// </summary>
public sealed record NotificationInboxItemResponse(
    Guid Id,
    string Subject,
    string Body,
    DateTimeOffset CreatedOnUtc,
    DateTimeOffset? ReadAt,
    string? ActionUrl);

/// <summary>
/// A page of the inbox with the unread count for the whole inbox beside it.
///
/// <para>
/// The count rides here rather than behind an endpoint of its own, so a client renders a badge from a page it
/// was fetching anyway. The alternative in practice is to fetch every row and count client-side, which turns a
/// badge into an unbounded query.
/// </para>
///
/// <para>
/// <c>UnreadCount</c> spans the inbox, not the page — a badge that changed when the user turned a page would
/// be describing the page.
/// </para>
/// </summary>
public sealed record NotificationInboxResponse(
    PagedResponse<NotificationInboxItemResponse> Page,
    int UnreadCount);

/// <summary>One channel and whether the caller wants notifications on it. Every channel is reported; a channel
/// the user has never set reads as enabled, which is how the dispatcher treats it.</summary>
public sealed record NotificationPreferenceResponse(string Channel, bool IsEnabled);
