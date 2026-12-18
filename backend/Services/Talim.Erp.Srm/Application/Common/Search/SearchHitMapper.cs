using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Common.Search;

/// <summary>
/// The pure projection of a search row onto a hit (spec §3.3). It is handed everything it needs — the ancestor
/// links, the resolved names, the tokens — and never reaches for a repository, the feed's precedent.
/// <para>
/// Shared by the page and the palette slices through <see cref="SearchHitNamer"/>, so it lives beside the namer in
/// the shared search layer; it takes the read side's row and plain values, no slice's types.
/// </para>
/// </summary>
public static class SearchHitMapper
{
    /// <summary>A note's title is its body's first 120 characters, shown separately; its excerpt starts after them.
    /// </summary>
    private const int NoteTitleLength = 120;

    /// <summary>
    /// The row's parent: the most specific ancestor the caller may read, walked from the row's direct owner, or
    /// null when none is readable.
    /// <list type="bullet">
    /// <item>Partners and Campaigns have no parent.</item>
    /// <item>Contacts: their Partner.</item>
    /// <item>Projects: Partner, then Campaign (siblings; Partner preferred).</item>
    /// <item>Tasks, Notes, Documents: the direct owner, then that owner's own chain.</item>
    /// </list>
    /// A Task, Project or Contact owner absent from <paramref name="ancestors"/> no longer exists (or is
    /// soft-deleted): the chain stops there, so a link to a record that is gone is never offered. An unreadable
    /// type is never returned, so its name is never asked for — a partner's name cannot reach a caller without
    /// <c>srm:partners.read</c>.
    /// </summary>
    public static InteractionEntityReference? ParentOf(
        SearchRow row, SearchAncestors ancestors, IReadOnlyCollection<SrmModule> readable)
    {
        foreach (var candidate in Chain(row, ancestors))
        {
            if (readable.Contains(candidate.EntityType))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    /// The hit for one row. <paramref name="parent"/> comes from <see cref="ParentOf"/>; its name is null when
    /// <paramref name="parentNames"/> could not resolve it (the link is kept). A responsible user missing from
    /// <paramref name="userNames"/> is named by their id (house convention). The excerpt is built for Notes and
    /// Documents only, around the first token match.
    /// </summary>
    public static SearchHitDto ToHit(
        SearchRow row,
        InteractionEntityReference? parent,
        InteractionEntityNames parentNames,
        IReadOnlyDictionary<Guid, string> userNames,
        IReadOnlyList<SearchToken> tokens) =>
        new(
            row.Type.Name,
            row.EntityId,
            row.Title,
            row.Code,
            Excerpt(row, tokens),
            row.Status,
            SearchStatusCatalog.DisplayName(row.Type, row.Status),
            parent is { } p
                ? new SearchParentDto(p.EntityType.Name, p.EntityId, parentNames.NameFor(p.EntityType, p.EntityId))
                : null,
            row.ResponsibleUserId is { } userId
                ? new UserRefDto(userId, userNames.TryGetValue(userId, out var name) ? name : userId.ToString())
                : null,
            row.UpdatedOnUtc);

    private static string? Excerpt(SearchRow row, IReadOnlyList<SearchToken> tokens)
    {
        if (row.Type == SrmModule.Notes)
        {
            return SearchExcerpt.Build(row.Body, Texts(tokens), NoteTitleLength);
        }

        if (row.Type == SrmModule.Documents)
        {
            return SearchExcerpt.Build(row.Body, Texts(tokens));
        }

        return null;
    }

    private static string[] Texts(IReadOnlyList<SearchToken> tokens) => [.. tokens.Select(t => t.Text)];

    /// <summary>The row's ancestors in preference order, nearest first.</summary>
    private static IEnumerable<InteractionEntityReference> Chain(SearchRow row, SearchAncestors ancestors)
    {
        if (row.Type == SrmModule.Partners || row.Type == SrmModule.Campaigns)
        {
            return [];
        }

        if (row.Type == SrmModule.Contacts)
        {
            return Refs((SrmModule.Partners, row.PartnerId));
        }

        if (row.Type == SrmModule.Projects)
        {
            return Refs((SrmModule.Partners, row.PartnerId), (SrmModule.Campaigns, row.CampaignId));
        }

        // Tasks, Notes, Documents: a Tasks row carries no TaskId of its own, so the same walk serves all three.
        return OwnerChain(row.TaskId, row.ProjectId, row.ContactId, row.PartnerId, row.CampaignId, ancestors);
    }

    /// <summary>The direct owner (exactly one is set; the most specific wins if several are) and its chain.
    /// </summary>
    private static IEnumerable<InteractionEntityReference> OwnerChain(
        Guid? taskId, Guid? projectId, Guid? contactId, Guid? partnerId, Guid? campaignId, SearchAncestors ancestors)
    {
        if (taskId is { } task)
        {
            return ancestors.Tasks.TryGetValue(task, out var links)
                ? Prepend(SrmModule.Tasks, task,
                    OwnerChain(null, links.ProjectId, links.ContactId, links.PartnerId, links.CampaignId, ancestors))
                : [];
        }

        if (projectId is { } project)
        {
            return ancestors.Projects.TryGetValue(project, out var links)
                ? Prepend(SrmModule.Projects, project,
                    Refs((SrmModule.Partners, links.PartnerId), (SrmModule.Campaigns, links.CampaignId)))
                : [];
        }

        if (contactId is { } contact)
        {
            return ancestors.Contacts.TryGetValue(contact, out var links)
                ? Prepend(SrmModule.Contacts, contact, Refs((SrmModule.Partners, links.PartnerId)))
                : [];
        }

        return Refs((SrmModule.Partners, partnerId), (SrmModule.Campaigns, campaignId));
    }

    private static IEnumerable<InteractionEntityReference> Prepend(
        SrmModule type, Guid id, IEnumerable<InteractionEntityReference> rest) =>
        rest.Prepend(new InteractionEntityReference(type, id));

    private static IEnumerable<InteractionEntityReference> Refs(params (SrmModule Type, Guid? Id)[] refs) =>
        refs.Where(r => r.Id is not null).Select(r => new InteractionEntityReference(r.Type, r.Id!.Value));
}
