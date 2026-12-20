using Talim.Erp.Identity.Domain.Aggregates.Authorization;

namespace Talim.Erp.Identity.Application.Contracts.Persistence;

public interface IUserRoleAuditRepository
{
    /// <summary>Stages an append-only audit entry; persisted by the command's transaction.</summary>
    void Add(UserRoleAuditEntry entry);

    /// <summary>The user's access-change history, most recent first.</summary>
    Task<IReadOnlyList<UserRoleAuditEntry>> ListByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
}
