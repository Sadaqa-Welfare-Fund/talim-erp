using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.SharedKernel.Repositories;

namespace Talim.Erp.Identity.Application.Contracts.Persistence;

public interface IUserRepository : IRepository<User>, IReadRepository<User>
{
    Task<User?> GetByExternalIdAsync(string externalId, CancellationToken cancellationToken = default);
    Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default);
    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Tracked load by local id that also sees soft-deleted users — for the lifecycle commands
    /// (idempotent delete, 409 on deactivate/reactivate of a deleted member).</summary>
    Task<User?> GetByIdIncludingDeletedAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Untracked load by Keycloak id that also sees soft-deleted users — for <c>/me</c> of a deleted caller
    /// and the seed task (which must skip, not re-provision, a deleted seed admin).</summary>
    Task<User?> GetByExternalIdIncludingDeletedAsync(string externalId, CancellationToken cancellationToken = default);

    /// <summary>Users by local id, <b>including soft-deleted ones</b>: feeds display names for history, which must
    /// keep naming people who have since been deleted.</summary>
    Task<IReadOnlyList<User>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<User>> GetByExternalIdsAsync(IEnumerable<string> externalIds, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<User>> ListActiveAsync(CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<User> Items, int TotalCount)> ListActivePagedAsync(int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>Paged user list with optional filters (AND): case-insensitive <paramref name="search"/> over
    /// username/email/first/last, restrict to assignees of <paramref name="roleId"/>, and include inactive users
    /// when <paramref name="includeInactive"/>. Totals reflect the filtered set.</summary>
    Task<(IReadOnlyList<User> Items, int TotalCount)> ListPagedAsync(
        int page, int pageSize, string? search, Guid? roleId, bool includeInactive, CancellationToken cancellationToken = default);
    Task<Dictionary<string, User>> GetAllIndexedByExternalIdAsync(CancellationToken cancellationToken = default);
}
