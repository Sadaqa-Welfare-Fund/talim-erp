namespace Talim.Erp.Srm.Application.Features.Projects.Mappers;

/// <summary>
/// The names a project's references resolve to: looked up by the handler, handed to the mapper. Exists so the
/// mapper stays a pure projection — it is given the names, it never reaches for a repository.
/// <para>
/// The name is narrower than the contents: the campaign the project runs under and the partner delivering it
/// fold in here too, and neither is a catalogue. They need no separate structure — the map is keyed by
/// <c>Guid</c>, and the ids are v4 <c>Guid</c>s from <c>Entity</c>'s constructor, so two of them agreeing is a
/// 122-random-bit coincidence rather than something a per-table constraint is holding off.
/// <c>ContactCatalogueNames</c>, <c>PartnerCatalogueNames</c> and <c>CampaignCatalogueNames</c> carry the same
/// inaccuracy for the same reason; renaming the four together is its own change, and renaming this one alone
/// would only make the family inconsistent.
/// </para>
/// </summary>
/// <remarks>
/// Built from one lookup per reference, never one per row, and never filtered by <c>IsActive</c>, status or
/// archived state — a project referencing a retired type or a closed campaign still reads back with that row's
/// name.
/// </remarks>
public sealed class ProjectCatalogueNames
{
    private readonly Dictionary<Guid, string> _names;

    private ProjectCatalogueNames(Dictionary<Guid, string> names) => _names = names;

    public static ProjectCatalogueNames Empty { get; } = new([]);

    /// <summary>Folds every reference set into one id → name map, so a caller never has to say which set it is
    /// asking about. The sets are disjoint by construction — one lookup per reference, each against its own
    /// table, each returning distinct rows — and <c>Add</c> holds them to it rather than letting a later pair
    /// overwrite an earlier one. A duplicate key here is a resolver handing the same set in twice, which the
    /// indexer would swallow and answer with a plausible wrong name; failing where the map is built points at
    /// the mistake instead of at the response that showed it.</summary>
    public static ProjectCatalogueNames From(params IEnumerable<(Guid Id, string Name)>[] catalogues)
    {
        var names = new Dictionary<Guid, string>();
        foreach (var (id, name) in catalogues.SelectMany(c => c))
        {
            names.Add(id, name);
        }

        return new ProjectCatalogueNames(names);
    }

    /// <summary>The name for a reference, falling back to the id when the row is missing. A missing row should
    /// be impossible — every reference is an FK — so this reads as visibly wrong rather than a 500 if it ever
    /// happens.</summary>
    public string NameFor(Guid id) => _names.TryGetValue(id, out var name) ? name : id.ToString();
}
