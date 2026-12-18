using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Mappers;

/// <summary>
/// Resolves the names behind a campaign's references — its type, its tags, and the manager it names — so a response can
/// carry `{ id, name }` without the aggregate ever knowing what a CampaignType or a User is. Every handler
/// returning a full <c>CampaignDto</c> needs this — the writes as much as the read.
/// </summary>
public interface ICampaignCatalogueNameResolver
{
    /// <summary>Every reference a full campaign response names, its tags included (the list row carries none).</summary>
    Task<CampaignCatalogueNames> ResolveAsync(Campaign campaign, CancellationToken cancellationToken);

    /// <summary>One lookup per reference for a whole page: the campaign types in use, and the managers, each
    /// resolved in a single query.</summary>
    Task<CampaignCatalogueNames> ResolveForListAsync(
        IEnumerable<Campaign> campaigns, CancellationToken cancellationToken);
}

/// <inheritdoc />
public sealed class CampaignCatalogueNameResolver(
    ICampaignTypeRepository campaignTypeRepository,
    IUserDisplayNameDirectory users,
    ITagRepository tagRepository)
    : ICampaignCatalogueNameResolver
{
    public async Task<CampaignCatalogueNames> ResolveAsync(Campaign campaign, CancellationToken cancellationToken)
    {
        // Retired tags included — a campaign still reads back the name of a tag it carries. No tags, no lookup.
        var tags = campaign.TagIds.Count == 0
            ? []
            : await tagRepository.ListByIdsAsync(campaign.TagIds, cancellationToken);

        return await Build([campaign], cancellationToken, tags.Select(t => (t.Id, t.Name)));
    }

    public Task<CampaignCatalogueNames> ResolveForListAsync(
        IEnumerable<Campaign> campaigns, CancellationToken cancellationToken) =>
        Build(campaigns as IReadOnlyCollection<Campaign> ?? campaigns.ToList(), cancellationToken, []);

    private async Task<CampaignCatalogueNames> Build(
        IReadOnlyCollection<Campaign> page,
        CancellationToken cancellationToken,
        IEnumerable<(Guid Id, string Name)> tags)
    {
        // One query for the whole page — the ids collapse to the handful of type values in use.
        var types = await campaignTypeRepository.ListByIdsAsync(
            page.Select(c => c.CampaignTypeId), cancellationToken);

        // The manager is optional, so a page of unmanaged campaigns issues no user lookup at all. The seam does
        // not filter by active state — a campaign managed by somebody who has since left still reads with their
        // name.
        var managerIds = page
            .Where(c => c.ManagerUserId is not null)
            .Select(c => c.ManagerUserId!.Value)
            .Distinct()
            .ToList();
        var managerNames = managerIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await users.GetDisplayNamesAsync(managerIds, cancellationToken);

        return CampaignCatalogueNames.From(
            types.Select(t => (t.Id, t.Name)),
            managerNames.Select(pair => (pair.Key, pair.Value)),
            tags);
    }
}
