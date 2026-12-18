namespace Talim.Erp.Srm.Application.Features.Contacts.Mappers;

/// <summary>
/// The names a contact's references resolve to: looked up by the handler, handed to the mapper. Exists so the
/// mapper stays a pure projection — it is given the names, it never reaches for a repository.
/// <para>
/// The name is narrower than the contents: the linked partner folds in here too, and a partner is not a
/// catalogue. It needs no separate structure — the map is keyed by <c>Guid</c> and ids from different tables
/// cannot collide. <c>PartnerCatalogueNames</c> carries the same inaccuracy for the same reason; a third
/// non-catalogue reference is the point to rename both rather than keep documenting it.
/// </para>
/// </summary>
/// <remarks>
/// Built from one lookup per catalogue, never one per reference, and never filtered by <c>IsActive</c> — a
/// contact referencing a retired row still reads back with that row's name.
/// </remarks>
public sealed class ContactCatalogueNames
{
    private readonly Dictionary<Guid, string> _names;

    private ContactCatalogueNames(Dictionary<Guid, string> names) => _names = names;

    public static ContactCatalogueNames Empty { get; } = new([]);

    /// <summary>Folds every catalogue into one id → name map, so a caller never has to say which catalogue it is
    /// asking about. The sets are disjoint by construction — one lookup per reference, each against its own
    /// table, each returning distinct rows — and <c>Add</c> holds them to it rather than letting a later pair
    /// overwrite an earlier one. A duplicate key here is a resolver handing the same set in twice, which the
    /// indexer would swallow and answer with a plausible wrong name.</summary>
    public static ContactCatalogueNames From(params IEnumerable<(Guid Id, string Name)>[] catalogues)
    {
        var names = new Dictionary<Guid, string>();
        foreach (var (id, name) in catalogues.SelectMany(c => c))
        {
            names.Add(id, name);
        }

        return new ContactCatalogueNames(names);
    }

    /// <summary>
    /// The name for a reference, falling back to the id when the row is missing.
    /// <para>
    /// A missing row should be impossible — every reference is an FK, so the database refuses to orphan one.
    /// If it happens anyway the read still answers, carrying the bare id as its own name: visibly wrong rather
    /// than a <c>500</c> on a query.
    /// </para>
    /// </summary>
    public string NameFor(Guid id) => _names.TryGetValue(id, out var name) ? name : id.ToString();
}
