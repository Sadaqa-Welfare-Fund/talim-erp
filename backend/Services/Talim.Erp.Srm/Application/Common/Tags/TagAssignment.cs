using Ardalis.Result;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Common.Tags;

namespace Talim.Erp.Srm.Application.Common.Tags;

/// <summary>
/// The write-path check every taggable handler runs before handing tag ids to its aggregate. Shared so the
/// handlers cannot drift on what "named" means — the set is normalized first (<see cref="TagLinks.Normalize"/>),
/// so a repeated id is one reference and never a false "does not exist".
/// <para>
/// Two rules, in order: every named tag must exist; and a <em>retired</em> tag may not be newly assigned (rule A).
/// A retired tag the record already holds is kept, so editing an old record never fails because of its tags —
/// which is what <c>tag-catalogue</c> promises: readable where it is carried, never offered for new selections.
/// Once removed, a retired tag cannot be re-added.
/// </para>
/// <para>
/// Best-effort: a tag retired between this check and the save is accepted. Tags are not soft-deletable, so
/// there is no "deleted tag" case.
/// </para>
/// </summary>
public static class TagAssignment
{
    public const string UnknownTagsMessage = "One or more tag ids do not exist.";
    public const string RetiredTagsMessage = "One or more tag ids name a retired tag.";

    /// <summary>The most distinct tags one record may carry, and one list filter may name.</summary>
    public const int MaxTagsPerRecord = 50;

    public static readonly string TooManyTagsMessage = $"At most {MaxTagsPerRecord} tags may be named.";

    /// <summary>The cap, over the normalized set — duplicates and empty ids never push a request over it.</summary>
    public static bool WithinCap(IEnumerable<Guid>? tagIds) => TagLinks.Normalize(tagIds).Count <= MaxTagsPerRecord;

    /// <summary>Null when the assignment is allowed (or nothing is named — no lookup then); otherwise the
    /// validation error to return, on <c>TagIds</c>. <paramref name="held"/> is the set the record carries now —
    /// empty on create; on edit it requires the record's links to be loaded.</summary>
    public static async Task<ValidationError?> VerifyAsync(
        ITagRepository tags, IEnumerable<Guid>? tagIds, IEnumerable<Guid> held, CancellationToken cancellationToken)
    {
        var named = TagLinks.Normalize(tagIds);
        if (named.Count == 0)
        {
            return null;
        }

        var found = await tags.ListByIdsAsync(named, cancellationToken);
        return Verify(found, named, held);
    }

    /// <summary>The same check against tags already looked up — for a caller that fetched them once for several
    /// records (a batch create) and checks each in memory. <paramref name="found"/> may hold more tags than this
    /// record names; only the named ones are judged.</summary>
    public static ValidationError? Verify(
        IEnumerable<Tag> found, IEnumerable<Guid>? tagIds, IEnumerable<Guid> held)
    {
        var named = TagLinks.Normalize(tagIds);
        if (named.Count == 0)
        {
            return null;
        }

        var byId = found.ToDictionary(t => t.Id);
        if (named.Any(id => !byId.ContainsKey(id)))
        {
            return Error(UnknownTagsMessage);
        }

        var alreadyHeld = held.ToHashSet();
        return named.Any(id => !byId[id].IsActive && !alreadyHeld.Contains(id))
            ? Error(RetiredTagsMessage)
            : null;
    }

    private static ValidationError Error(string message) =>
        new() { Identifier = "TagIds", ErrorMessage = message };
}
