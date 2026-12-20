using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.Identity.Domain.Aggregates.User;

/// <summary>
/// Append-only audit of a team-member lifecycle change: who deactivated, reactivated or deleted whom, and when.
/// Written atomically with the <see cref="User"/> change, even when the member held no role (the per-role
/// revocations are audited separately as <c>UserRoleAuditEntry</c>). Never modified or deleted.
/// </summary>
public sealed class UserLifecycleAuditEntry : Entity
{
    public const string Deactivated = "Deactivated";
    public const string Reactivated = "Reactivated";
    public const string Deleted = "Deleted";

    private UserLifecycleAuditEntry()
    {
        Action = string.Empty;
    }

    private UserLifecycleAuditEntry(Guid userId, string action, Guid? actorUserId, DateTimeOffset occurredUtc)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        Action = action;
        ActorUserId = actorUserId;
        OccurredUtc = occurredUtc;
    }

    /// <summary>The local user whose lifecycle changed.</summary>
    public Guid UserId { get; private set; }

    /// <summary><see cref="Deactivated"/>, <see cref="Reactivated"/> or <see cref="Deleted"/>.</summary>
    public string Action { get; private set; }

    /// <summary>The local id of the admin who made the change; null for a system/non-request path.</summary>
    public Guid? ActorUserId { get; private set; }

    public DateTimeOffset OccurredUtc { get; private set; }

    public static UserLifecycleAuditEntry Record(Guid userId, string action, Guid? actorUserId, DateTimeOffset occurredUtc)
    {
        Guard.Against.Default(userId);
        Guard.Against.NullOrWhiteSpace(action);

        return new UserLifecycleAuditEntry(userId, action, actorUserId, occurredUtc);
    }
}
