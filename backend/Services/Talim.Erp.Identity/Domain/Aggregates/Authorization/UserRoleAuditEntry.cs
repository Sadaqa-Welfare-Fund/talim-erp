using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.Identity.Domain.Aggregates.Authorization;

/// <summary>
/// Append-only audit of a real user-role access change (ADR-0009): who assigned/revoked which role to whom, and
/// when. Written atomically with the <see cref="UserRole"/> mutation; never modified or deleted. Keeps
/// <see cref="UserRole"/> a thin link (the log carries the history, not a soft-deleted assignment).
/// </summary>
public sealed class UserRoleAuditEntry : Entity
{
    /// <summary>The two recorded actions. Plain strings (matching the sibling audit entity IdentitySyncHistory);
    /// a real state change is required to record either.</summary>
    public const string Assigned = "Assigned";
    public const string Revoked = "Revoked";

    private UserRoleAuditEntry()
    {
        RoleKey = string.Empty;
        Action = string.Empty;
    }

    private UserRoleAuditEntry(Guid userId, Guid roleId, string roleKey, string action, Guid? actorUserId, DateTimeOffset occurredUtc)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        RoleId = roleId;
        RoleKey = roleKey;
        Action = action;
        ActorUserId = actorUserId;
        OccurredUtc = occurredUtc;
    }

    /// <summary>The local user whose access changed.</summary>
    public Guid UserId { get; private set; }

    public Guid RoleId { get; private set; }

    /// <summary>Snapshot of the role key at the time, so history reads without a join and survives a role rename.</summary>
    public string RoleKey { get; private set; }

    /// <summary><see cref="Assigned"/> or <see cref="Revoked"/>.</summary>
    public string Action { get; private set; }

    /// <summary>The local id of the admin who made the change; null for a system/non-request path.</summary>
    public Guid? ActorUserId { get; private set; }

    public DateTimeOffset OccurredUtc { get; private set; }

    public static UserRoleAuditEntry Record(Guid userId, Guid roleId, string roleKey, string action, Guid? actorUserId, DateTimeOffset occurredUtc)
    {
        Guard.Against.Default(userId);
        Guard.Against.Default(roleId);
        Guard.Against.NullOrWhiteSpace(action);

        return new UserRoleAuditEntry(userId, roleId, roleKey ?? string.Empty, action, actorUserId, occurredUtc);
    }
}
