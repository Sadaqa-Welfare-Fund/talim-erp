using Talim.Erp.SharedKernel.Repositories;

namespace Talim.Erp.Notifications.Application.DTOs;

/// <summary>
/// A page of the caller's inbox with the unread count for the <em>whole</em> inbox beside it.
///
/// <para>
/// The count rides here rather than behind an endpoint of its own because a client renders an unread badge
/// from a page it was already fetching. The alternative in practice is what the reference implementation does:
/// fetch every row and count them client-side, which turns a badge into an unbounded query.
/// </para>
///
/// <para>
/// <see cref="UnreadCount"/> spans the inbox, not the page — a count that only described the page would
/// disagree with the badge the moment a user has more unread notifications than fit on one.
/// </para>
/// </summary>
public sealed record NotificationInboxDto(
    PaginationResult<NotificationDto> Page,
    int UnreadCount);
