using Talim.Erp.SharedKernel.Identity;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// A user-name seam that names nobody, for the suites that build a real SRM resolver against a real database.
/// <para>
/// The real implementation lives in Identity and reads Identity's tables, which this suite does not stand up —
/// and the question these tests ask is whether the SRM catalogues resolve, not whether Identity does. A partner
/// or project carrying a user id here simply falls back to rendering the id, which is the documented behaviour
/// for an unresolvable reference.
/// </para>
/// </summary>
internal sealed class NoUserNames : IUserDisplayNameDirectory
{
    public Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesAsync(
        IEnumerable<Guid> localUserIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
}
