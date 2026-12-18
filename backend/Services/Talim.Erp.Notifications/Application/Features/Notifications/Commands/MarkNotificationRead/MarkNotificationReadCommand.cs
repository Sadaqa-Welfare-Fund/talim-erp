using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Notifications.Application.Features.Notifications.Commands.MarkNotificationRead;

/// <summary>
/// Marks one of the caller's notifications read.
///
/// <para>
/// Carries no user, for the same reason <c>GetUserNotificationsQuery</c> does not: a command that cannot
/// express "somebody else's notification" cannot mark one. The reference implementation takes the user id from
/// the request body and compares it to the notification's recipient, which compares one client-supplied value
/// against another — a caller who knows a colleague's id can mark that colleague's notifications read.
/// </para>
///
/// <para>
/// Deliberately <strong>not</strong> <c>ITransactional</c>. The handler issues one conditional statement and
/// stages nothing, so <c>TransactionBehavior</c> would find no dirty context and open no transaction. A single
/// statement is atomic on its own.
/// </para>
/// </summary>
public sealed record MarkNotificationReadCommand(Guid NotificationId) : IRequest<Result>;
