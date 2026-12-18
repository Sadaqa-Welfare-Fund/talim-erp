using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.Identity.Domain.Aggregates.Authorization;

/// <summary>
/// App-owned assignment of a <see cref="Role"/> to a user, keyed on the canonical local user UUID
/// (ADR-0005 / ADR-0009). The pair (<see cref="UserId"/>, <see cref="RoleId"/>) is unique. This is the
/// source of a user's roles once the resolver reads it (a later change); in this change it is recorded
/// but not yet consulted for authorization.
/// </summary>
public sealed class UserRole : AuditableEntity, IAggregateRoot
{
    private UserRole() { }

    private UserRole(Guid userId, Guid roleId)
    {
        Id = Guid.NewGuid();
        UserId = userId;
        RoleId = roleId;
    }

    /// <summary>The local user UUID (never the external IdP subject).</summary>
    public Guid UserId { get; private set; }

    public Guid RoleId { get; private set; }

    public static UserRole Create(Guid userId, Guid roleId)
    {
        Guard.Against.Default(userId);
        Guard.Against.Default(roleId);

        return new UserRole(userId, roleId);
    }
}
