using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Tasks.Mappers;

/// <summary>Resolves a task's references — its type, its tags, the users it names, and whichever of partner,
/// campaign, project or contact it hangs off — to their names, one lookup per reference for the whole page.
/// Only the owner references some row in the page actually carries are queried: a task has exactly one owner,
/// so three of the four lookups are skipped entirely for any page whose rows all hang off the same kind of
/// owner. The users are resolved through a cross-module
/// seam rather than a repository, this module having no table to read them from.</summary>
public sealed class TaskCatalogueNameResolver(
    ITaskTypeRepository taskTypes,
    ITagRepository tags,
    IUserDisplayNameDirectory users,
    IPartnerRepository partners,
    ICampaignRepository campaigns,
    IProjectRepository projects,
    IContactRepository contacts)
    : ITaskCatalogueNameResolver
{
    public Task<TaskCatalogueNames> ResolveForListAsync(IEnumerable<TaskItem> tasks, CancellationToken ct) =>
        Build(tasks, ct);

    public Task<TaskCatalogueNames> ResolveAsync(TaskItem task, CancellationToken ct) =>
        Build([task], ct);

    private async Task<TaskCatalogueNames> Build(IEnumerable<TaskItem> tasks, CancellationToken ct)
    {
        var list = tasks.ToList();
        if (list.Count == 0)
        {
            return TaskCatalogueNames.Empty;
        }

        // Required on every task, so these two always run.
        var types = await taskTypes.ListByIdsAsync(list.Select(t => t.TaskTypeId), ct);
        var tagIds = list.SelectMany(t => t.TagIds).ToList();
        var tagRows = tagIds.Count == 0 ? [] : await tags.ListByIdsAsync(tagIds, ct);

        // The owner references are optional and mutually exclusive: skipping the empty ones is not a
        // micro-optimisation, it is three queries a typical page never issues.
        var partnerIds = Ids(list, t => t.PartnerId);
        var campaignIds = Ids(list, t => t.CampaignId);
        var projectIds = Ids(list, t => t.ProjectId);
        var contactIds = Ids(list, t => t.ContactId);

        var ptrs = partnerIds.Count == 0 ? [] : await partners.ListByIdsAsync(partnerIds, ct);
        var cmps = campaignIds.Count == 0 ? [] : await campaigns.ListByIdsAsync(campaignIds, ct);
        var prjs = projectIds.Count == 0 ? [] : await projects.ListByIdsAsync(projectIds, ct);
        var ctcs = contactIds.Count == 0 ? [] : await contacts.ListByIdsAsync(contactIds, ct);

        // The assignee is required, so this lookup always has work; the two transition actors fold into the
        // same call rather than costing one each. The seam does not filter by active state — a task assigned to
        // somebody who has since left still reads with their name.
        var userIds = list
            .SelectMany(t => new[] { (Guid?)t.AssigneeUserId, t.BlockedByUserId, t.CancelledByUserId })
            .Where(id => id is not null)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();
        var userNames = await users.GetDisplayNamesAsync(userIds, ct);

        return TaskCatalogueNames.From(
            types.Select(t => (t.Id, t.Name)),
            tagRows.Select(t => (t.Id, t.Name)),
            userNames.Select(pair => (pair.Key, pair.Value)),
            ptrs.Select(p => (p.Id, p.Name)),
            cmps.Select(c => (c.Id, c.Name)),
            // A project's display label is its title, not a `Name` property — the only reference here whose
            // accessor differs.
            prjs.Select(p => (p.Id, p.Title)),
            ctcs.Select(c => (c.Id, c.Name)));
    }

    private static List<Guid> Ids(IEnumerable<TaskItem> tasks, Func<TaskItem, Guid?> select) =>
        tasks.Select(select).Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();
}
