using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Projects.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Projects.Mappers;

/// <summary>Resolves a project's references — its type, country and currency, the campaign it runs under, the
/// partner that delivers it, and the users it names — to their names, one lookup per reference for the whole
/// page. The campaign, the partner and the users are not catalogues, but a response names them the same way and
/// for the same reason: an id alone cannot be displayed. The users are reached through a cross-module seam
/// rather than a repository, this module having no table to read them from.</summary>
public sealed class ProjectCatalogueNameResolver(
    IProjectTypeRepository projectTypes,
    ICountryRepository countries,
    ICityRepository cities,
    ICurrencyRepository currencies,
    IUserDisplayNameDirectory users,
    ICampaignRepository campaigns,
    IPartnerRepository partners,
    ITagRepository tagRepository)
    : IProjectCatalogueNameResolver
{
    public Task<ProjectCatalogueNames> ResolveForListAsync(IEnumerable<Project> projects, CancellationToken ct) =>
        Build(projects, ct, []);

    public async Task<ProjectCatalogueNames> ResolveAsync(Project project, CancellationToken ct)
    {
        // Retired tags included — a project still reads back the name of a tag it carries. No tags, no lookup.
        var tags = project.TagIds.Count == 0
            ? []
            : await tagRepository.ListByIdsAsync(project.TagIds, ct);

        return await Build([project], ct, tags.Select(t => (t.Id, t.Name)));
    }

    private async Task<ProjectCatalogueNames> Build(
        IEnumerable<Project> projects, CancellationToken ct, IEnumerable<(Guid Id, string Name)> tags)
    {
        var list = projects.ToList();
        if (list.Count == 0)
        {
            return ProjectCatalogueNames.Empty;
        }

        var types = await projectTypes.ListByIdsAsync(list.Select(p => p.ProjectTypeId), ct);
        var ctys = await countries.ListByIdsAsync(list.Select(p => p.CountryId), ct);
        var curs = await currencies.ListByIdsAsync(list.Select(p => p.CurrencyId), ct);

        // The city is optional, so a page of city-less projects issues no lookup at all.
        var cityIds = list.Where(p => p.CityId is not null).Select(p => p.CityId!.Value).Distinct().ToList();
        var cityRows = cityIds.Count == 0
            ? []
            : await cities.ListByIdsAsync(cityIds, ct);

        // Both are required scalar columns on the project, so there is no unlinked case to skip the way a
        // contact's optional partner has: every project in the page contributes an id to each lookup.
        var cmps = await campaigns.ListByIdsAsync(list.Select(p => p.CampaignId), ct);
        var ptrs = await partners.ListByIdsAsync(list.Select(p => p.PartnerId), ct);

        // Both user references are optional, so a page of unmanaged, unpaused projects issues no user lookup at
        // all. The seam does not filter by active state — a project managed by somebody who has since left still
        // reads with their name.
        var userIds = list
            .SelectMany(p => new[] { p.ManagerUserId, p.PausedByUserId })
            .Where(id => id is not null)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();
        var userNames = userIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await users.GetDisplayNamesAsync(userIds, ct);

        return ProjectCatalogueNames.From(
            types.Select(t => (t.Id, t.Name)),
            ctys.Select(c => (c.Id, c.Name)),
            cityRows.Select(c => (c.Id, c.Name)),
            curs.Select(c => (c.Id, c.Name)),
            userNames.Select(pair => (pair.Key, pair.Value)),
            cmps.Select(c => (c.Id, c.Name)),
            ptrs.Select(p => (p.Id, p.Name)),
            tags);
    }
}
