using Talim.Erp.Identity.Domain.Aggregates.User;

namespace Talim.Erp.Identity.Application.Contracts.Persistence;

public interface IUserLifecycleAuditRepository
{
    /// <summary>Stages an append-only lifecycle audit entry; persisted by the command's transaction.</summary>
    void Add(UserLifecycleAuditEntry entry);

    /// <summary>The user's lifecycle history, most recent first.</summary>
    Task<IReadOnlyList<UserLifecycleAuditEntry>> ListByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
}
