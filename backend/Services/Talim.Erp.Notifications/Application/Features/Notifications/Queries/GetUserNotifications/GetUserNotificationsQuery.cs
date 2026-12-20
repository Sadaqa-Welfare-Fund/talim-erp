using Ardalis.Result;
using Talim.Erp.Notifications.Application.DTOs;
using Mediator;

namespace Talim.Erp.Notifications.Application.Features.Notifications.Queries.GetUserNotifications;

/// <summary>
/// The caller's own inbox.
///
/// <para>
/// <strong>There is no user parameter, and its absence is the security control.</strong> This query used to
/// take one, and an endpoint built on it would have served whichever user a client named. The alternative —
/// accept an id and compare it against the caller — is the same behaviour with a failure mode: it holds until
/// somebody adds a second endpoint and forgets the comparison. A query that cannot express "somebody else"
/// cannot serve somebody else. The recipient comes from <c>ICurrentUserContext</c> in the handler.
/// </para>
/// </summary>
public sealed record GetUserNotificationsQuery(
    int PageNumber = 1,
    int PageSize = 20,
    bool UnreadOnly = false) : IRequest<Result<NotificationInboxDto>>;
