using Talim.Erp.Srm.Application.Contracts.Persistence;

namespace Talim.Erp.Srm.Application.Common;

/// <summary>
/// Names interaction subjects through the bespoke repository of each aggregate that owns them.
/// <para>
/// One <c>ListByIdsAsync</c> per entity type present on the page. Not a micro-optimisation: a page of twenty
/// rows about twelve partners and four tasks costs two queries here and would cost sixteen if each row resolved
/// itself — and the sixteenth would be issued while the first is still being mapped.
/// </para>
/// <para>
/// A type absent from the page asks nothing. That is what keeps a feed filtered to one module from paying for
/// four repositories it never touches.
/// </para>
/// </summary>
public sealed class InteractionEntityNameResolver(
    IPartnerRepository partners,
    IContactRepository contacts,
    ICampaignRepository campaigns,
    IProjectRepository projects,
    ITaskRepository tasks) : IInteractionEntityNameResolver
{
    private readonly IPartnerRepository _partners = partners;
    private readonly IContactRepository _contacts = contacts;
    private readonly ICampaignRepository _campaigns = campaigns;
    private readonly IProjectRepository _projects = projects;
    private readonly ITaskRepository _tasks = tasks;

    public async Task<InteractionEntityNames> ResolveAsync(
        IEnumerable<InteractionEntityReference> references, CancellationToken cancellationToken)
    {
        var byType = references
            .Where(reference => reference.EntityId != Guid.Empty)
            .GroupBy(reference => reference.EntityType)
            .ToDictionary(group => group.Key, group => group.Select(r => r.EntityId).Distinct().ToList());

        if (byType.Count == 0)
        {
            return InteractionEntityNames.Empty;
        }

        var names = new Dictionary<InteractionEntityReference, string>();

        foreach (var (entityType, ids) in byType)
        {
            foreach (var (id, name) in await LookUpAsync(entityType, ids, cancellationToken))
            {
                names[new InteractionEntityReference(entityType, id)] = name;
            }
        }

        return InteractionEntityNames.From(names);
    }

    /// <summary>
    /// The names for one type's ids, through that aggregate's own repository.
    /// <para>
    /// The display name differs per aggregate — a partner, a contact and a campaign have a <c>Name</c>; a project
    /// and a task have a <c>Title</c> — so the projection is written per type rather than through a shared
    /// interface. Adding one to the domain purely so this method could be shorter would be the read side asking
    /// the domain to grow a type for its convenience, which is the reason <c>IActivityActorNameResolver</c> takes
    /// stamps rather than rows.
    /// </para>
    /// <para>
    /// A module with no activity log resolves nothing and asks nothing. Notes and Documents are members of
    /// <see cref="SrmModule"/> and keep no log yet, so a page can never carry a reference to one; when they gain
    /// logs, they gain a branch here and nothing else changes.
    /// </para>
    /// </summary>
    private async Task<IEnumerable<(Guid Id, string Name)>> LookUpAsync(
        SrmModule entityType, IReadOnlyList<Guid> ids, CancellationToken cancellationToken)
    {
        if (entityType == SrmModule.Partners)
        {
            return (await _partners.ListByIdsAsync(ids, cancellationToken)).Select(p => (p.Id, p.Name));
        }

        if (entityType == SrmModule.Contacts)
        {
            return (await _contacts.ListByIdsAsync(ids, cancellationToken)).Select(c => (c.Id, c.Name));
        }

        if (entityType == SrmModule.Campaigns)
        {
            return (await _campaigns.ListByIdsAsync(ids, cancellationToken)).Select(c => (c.Id, c.Name));
        }

        if (entityType == SrmModule.Projects)
        {
            return (await _projects.ListByIdsAsync(ids, cancellationToken)).Select(p => (p.Id, p.Title));
        }

        if (entityType == SrmModule.Tasks)
        {
            return (await _tasks.ListByIdsAsync(ids, cancellationToken)).Select(t => (t.Id, t.Title));
        }

        return [];
    }
}
