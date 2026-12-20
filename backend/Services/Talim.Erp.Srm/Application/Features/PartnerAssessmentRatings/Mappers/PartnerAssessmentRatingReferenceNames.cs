namespace Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Mappers;

/// <summary>
/// The names a rating's references resolve to: looked up by the handler, handed to the mapper. Exists so the
/// mapper stays a pure projection — it is given the names, it never reaches for a repository.
/// <para>
/// Two references, from two different places: the criterion is a catalogue row in this module, the rater is a
/// user in another one. They fold into a single id → name map because the ids come from different tables and
/// cannot collide. <c>NoteReferenceNames</c> is the same shape for the same reasons.
/// </para>
/// </summary>
/// <remarks>
/// Built from one lookup per reference kind, never one per row, and never filtered by <c>IsActive</c>, by
/// partner type, or by anything else. A rating against a criterion that has since been retired — or one
/// belonging to a partner type the partner has since left — still reads back with that criterion's name, and a
/// rating given by somebody who has since been deactivated still names them. Filtering here would rewrite
/// history every time a criterion is retired or an account is closed.
/// </remarks>
public sealed class PartnerAssessmentRatingReferenceNames
{
    private readonly Dictionary<Guid, string> _names;

    private PartnerAssessmentRatingReferenceNames(Dictionary<Guid, string> names) => _names = names;

    public static PartnerAssessmentRatingReferenceNames Empty { get; } = new([]);

    /// <summary>Folds every reference set into one id → name map, so a caller never has to say which set it is
    /// asking about. The sets are disjoint by construction — one lookup per kind, each against its own table —
    /// and <c>Add</c> holds them to it rather than letting a later pair overwrite an earlier one. A duplicate
    /// key here means a resolver handed the same set in twice, which the indexer would swallow and answer with
    /// a plausible wrong name; failing where the map is built points at the mistake instead of at the response
    /// that showed it.</summary>
    public static PartnerAssessmentRatingReferenceNames From(
        params IEnumerable<(Guid Id, string Name)>[] references)
    {
        var names = new Dictionary<Guid, string>();
        foreach (var (id, name) in references.SelectMany(r => r))
        {
            names.Add(id, name);
        }

        return new PartnerAssessmentRatingReferenceNames(names);
    }

    /// <summary>The name for a reference, falling back to the id when the row is missing.
    /// <para>
    /// For the criterion that should be impossible — it is an FK, and the catalogue offers no delete — so a
    /// fallback there reads as visibly wrong rather than as a 500. For the rater it is the real fallback: that
    /// id carries no foreign key, this module has no users table, and a user the local mirror has not seen
    /// renders as their id rather than as nothing. <c>srm-user-references</c> requires exactly this degradation.
    /// </para></summary>
    public string NameFor(Guid id) => _names.TryGetValue(id, out var name) ? name : id.ToString();
}
