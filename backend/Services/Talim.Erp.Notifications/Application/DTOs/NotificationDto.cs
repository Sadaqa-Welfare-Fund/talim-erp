namespace Talim.Erp.Notifications.Application.DTOs;

/// <summary>
/// One row of a user's inbox.
///
/// <para>
/// <strong>No recipient contact details.</strong> The caller is the recipient, so an email address and a phone
/// number answer a question nobody asked — and they turn any future scoping mistake into an exposure of
/// contact details rather than of message text. They were carried here once, and removing them from the record
/// rather than dropping them in a projection is deliberate: a field that exists only to be dropped is one the
/// next projection re-adds by copying the first.
/// </para>
///
/// <para>
/// <strong>No dispatch status.</strong> <c>Pending</c>/<c>Dispatched</c>/<c>Delivered</c>/<c>Failed</c>
/// describe the dispatcher's progress, not the user's mail. Surfacing it invites a client to filter on it and
/// hide notifications that are merely one poll interval old. What the user needs to know is whether they have
/// read it, which is <see cref="ReadAt"/>.
/// </para>
///
/// <para>
/// <see cref="ReadAt"/> is a timestamp rather than a boolean because a client can derive "unread" from a
/// timestamp and cannot derive "read three days ago" from a bool. <see cref="ActionUrl"/> is lifted out of the
/// notification's metadata into a field of its own: it is the one key every client needs on every row, and
/// leaving it in the dictionary makes each of them re-implement the same case-sensitive lookup.
/// </para>
/// </summary>
public sealed record NotificationDto(
    Guid Id,
    string Subject,
    string Body,
    DateTimeOffset CreatedUtc,
    DateTimeOffset? ReadAt,
    string? ActionUrl);
