namespace Talim.Erp.Srm.Application.Features.Tasks.Mappers;

/// <summary>
/// The names a task's references resolve to: looked up by the handler, handed to the mapper. Exists so the
/// mapper stays a pure projection — it is given the names, it never reaches for a repository.
/// <para>
/// The name is narrower than the contents: the partner, campaign, project or contact a task hangs off folds in
/// here too, and none of those is a catalogue. They need no separate structure — the map is keyed by
/// <c>Guid</c>, and the ids are v4 <c>Guid</c>s from <c>Entity</c>'s constructor, so two of them agreeing is a
/// 122-random-bit coincidence rather than something a per-table constraint is holding off.
/// <c>ProjectCatalogueNames</c> and its siblings carry the same inaccuracy for the same reason.
/// </para>
/// </summary>
/// <remarks>
/// Built from one lookup per reference, never one per row, and never filtered by <c>IsActive</c> or status — a
/// task referencing a retired tag or a cancelled project still reads back with that row's name.
/// </remarks>
public sealed class TaskCatalogueNames
{
    private readonly Dictionary<Guid, string> _names;

    private TaskCatalogueNames(Dictionary<Guid, string> names) => _names = names;

    public static TaskCatalogueNames Empty { get; } = new([]);

    /// <summary>Folds every reference set into one id → name map, so a caller never has to say which set it is
    /// asking about. The sets are disjoint by construction — one lookup per reference, each against its own
    /// table, each returning distinct rows — and <c>Add</c> holds them to it rather than letting a later pair
    /// overwrite an earlier one. A duplicate key here is a resolver handing the same set in twice, which the
    /// indexer would swallow and answer with a plausible wrong name; failing where the map is built points at
    /// the mistake instead of at the response that showed it.</summary>
    public static TaskCatalogueNames From(params IEnumerable<(Guid Id, string Name)>[] references)
    {
        var names = new Dictionary<Guid, string>();
        foreach (var (id, name) in references.SelectMany(r => r))
        {
            names.Add(id, name);
        }

        return new TaskCatalogueNames(names);
    }

    /// <summary>The name for a reference, falling back to the id when the row is missing. A missing row should
    /// be impossible — every reference is an FK — so this reads as visibly wrong rather than a 500 if it ever
    /// happens.</summary>
    public string NameFor(Guid id) => _names.TryGetValue(id, out var name) ? name : id.ToString();
}
