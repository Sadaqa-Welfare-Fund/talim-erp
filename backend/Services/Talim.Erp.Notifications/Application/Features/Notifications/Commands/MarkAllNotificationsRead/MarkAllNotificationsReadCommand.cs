using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Notifications.Application.Features.Notifications.Commands.MarkAllNotificationsRead;

/// <summary>
/// Clears the caller's unread inbox.
///
/// <para>
/// No parameters at all: the caller is the subject and there is nothing else to decide. Like
/// <c>MarkNotificationReadCommand</c> it is not <c>ITransactional</c> — one statement, nothing staged.
/// </para>
/// </summary>
public sealed record MarkAllNotificationsReadCommand : IRequest<Result>;
