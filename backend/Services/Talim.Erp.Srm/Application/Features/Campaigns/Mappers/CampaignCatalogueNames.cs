namespace Talim.Erp.Srm.Application.Features.Campaigns.Mappers;

/// <summary>
/// The catalogue names a campaign's references resolve to: looked up by the handler, handed to the mapper.
/// Exists so the mapper stays a pure projection — it is given the names, it never reaches for a repository.
/// A campaign's catalogue references are its type and its tags; the manager folds into the same map.
/// </summary>
/// <remarks>
/// Built from one lookup per catalogue, never one per reference, and never filtered by <c>IsActive</c> — a
/// campaign referencing a retired type still reads back with that type's name.
/// </remarks>
public sealed class CampaignCatalogueNames
{
    private readonly Dictionary<Guid, string> _names;

    private CampaignCatalogueNames(Dictionary<Guid, string> names) => _names = names;

    public static CampaignCatalogueNames Empty { get; } = new([]);

    /// <summary>Folds every catalogue into one id → name map. The sets are disjoint by construction — one lookup
    /// per reference, each against its own table, each returning distinct rows — and <c>Add</c> holds them to it
    /// rather than letting a later pair overwrite an earlier one, which is how the map would come to answer one
    /// reference with another's name.</summary>
    public static CampaignCatalogueNames From(params IEnumerable<(Guid Id, string Name)>[] catalogues)
    {
        var names = new Dictionary<Guid, string>();
        foreach (var (id, name) in catalogues.SelectMany(c => c))
        {
            names.Add(id, name);
        }

        return new CampaignCatalogueNames(names);
    }

    /// <summary>The name for a reference, falling back to the id when the row is missing. A missing row should
    /// be impossible — the type is an FK — so this reads as visibly wrong rather than a 500 if it ever happens.</summary>
    public string NameFor(Guid id) => _names.TryGetValue(id, out var name) ? name : id.ToString();
}
