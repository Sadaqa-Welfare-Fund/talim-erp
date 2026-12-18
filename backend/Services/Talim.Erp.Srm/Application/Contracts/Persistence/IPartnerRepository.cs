using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Partners.Aggregates;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

public interface IPartnerRepository : IRepository<Partner>, IReadRepository<Partner>
{
    /// <summary>
    /// Loads a partner with its catalogue link rows — the read every handler returning a full
    /// <c>PartnerDto</c> needs, and the only one a full-replace write may use.
    /// <para>
    /// Deliberately not an override of the inherited <c>GetByIdAsync</c>: that resolves to <c>FindAsync</c> and
    /// silently returns the root alone, so a caller that needs the links and forgets gets empty collections
    /// rather than an error. Naming it separately keeps the dependency visible at the call site — a handler
    /// that reads or replaces references calls this one, and it is obvious which do.
    /// </para>
    /// </summary>
    Task<Partner?> GetWithReferencesAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// True when a partner with this id exists. Lives here rather than in the slice that asks: "does this
    /// partner id exist?" is a Partners rule, and it belongs to the aggregate that owns it however many
    /// features need the answer — today the contact write paths, which link a contact to a partner.
    /// </summary>
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// True when the partner with this id may be put on a new project: it is <c>Active</c> AND approved for new
    /// projects (<see cref="Partner.AssignableToNewProjects"/>). False for an unknown id as well, so a caller that
    /// wants to tell "missing" from "not usable" asks <see cref="ExistsAsync"/> first.
    /// <para>
    /// A Partners rule, so it lives on this repository however many slices ask — today the project create and the
    /// project edit when it moves a project to another partner.
    /// </para>
    /// </summary>
    Task<bool> IsAssignableToNewProjectsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// The partner rows for the supplied ids, in one lookup — what a read needs to name a partner it
    /// references, resolved for a whole page rather than one row at a time.
    /// <para>
    /// Does **not** filter by status: a contact linked to a suspended or rejected partner must still read back
    /// with that partner's name, on the same terms as a catalogue reference to a retired row.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<Partner>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);

    /// <summary>
    /// Every partner statistic in one call: the scalars, the four partitions and the two multi-valued tallies,
    /// each counted by the database.
    /// <para>
    /// One method rather than one per axis, and that is a deliberate difference from
    /// <c>ICampaignRepository.CountByStatusAsync</c>. Campaigns has a single axis, where a method per axis is the
    /// clearer shape; partners has six, where it would mean six signatures, six test doubles and six chances for
    /// a handler to forget one. Returning them together also makes the <b>query count an implementation
    /// detail</b> — collapsing today's several aggregates into fewer changes nothing outside the repository.
    /// </para>
    /// <para>
    /// Takes no filter because partner statistics take no parameters: the counted set is every partner. Partner
    /// is audited rather than soft-deletable, so there is no query filter in play either — a deleted partner is
    /// gone, not hidden, and this path adds no predicate of its own.
    /// </para>
    /// <para>
    /// Returns ids, not names, and only the values that have rows. Naming the open axes and seeding the empty
    /// members of the closed ones are decisions about the response, made where the response is built.
    /// </para>
    /// </summary>
    Task<PartnerStatisticCounts> GetStatisticsAsync(CancellationToken cancellationToken);
}
