using System.Linq.Expressions;
using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.Srm.Domain.Common.Tags;

/// <summary>
/// The tag-set mechanics every taggable aggregate delegates to, so the copies cannot drift (project-ruma grew
/// six, each with its own replacement semantics). The aggregate owns its link list and its typed navigation;
/// this owns the rules.
/// </summary>
public static class TagLinks
{
    /// <summary>The one definition of a supplied tag-id set: empty ids are not references and are dropped,
    /// duplicates collapse, <c>null</c> is the empty set. Shared by replacement, the write-path existence check
    /// and the list filter, so a duplicate id can never count as a missing one.</summary>
    public static List<Guid> Normalize(IEnumerable<Guid>? ids) => OwnerFilter.NonEmpty(ids);

    /// <summary>
    /// Replaces the set in full — passing nothing clears it — as a <em>diff</em>: links whose id is no longer
    /// named are removed, newly named ids are added, and links already held are left untouched.
    /// <para>
    /// Not clear-and-re-add. An unchanged set must produce no change-tracker churn, and a held link must stay
    /// distinguishable from a new one. Relies on the owner's links being loaded: against an unloaded collection
    /// every id looks new.
    /// </para>
    /// </summary>
    public static void Replace<TLink>(List<TLink> links, IEnumerable<Guid>? ids, Func<Guid, TLink> create)
        where TLink : TagLink
    {
        var wanted = Normalize(ids);

        links.RemoveAll(link => !wanted.Contains(link.TagId));

        foreach (var id in wanted.Where(id => links.TrueForAll(link => link.TagId != id)))
        {
            links.Add(create(id));
        }
    }

    /// <summary>
    /// The list filter's tag conjunction: one predicate per named tag, each an <c>EXISTS</c> over the owner's link
    /// rows, for the caller to apply as separate <c>Where</c> clauses — so they AND and every id added can only
    /// narrow. One <c>IN</c> would be OR, a different question. Nothing named yields no predicate.
    /// <para>
    /// <paramref name="tags"/> must select the owner's typed link <em>navigation</em> — the only shape that
    /// translates to SQL; an in-memory id projection cannot appear in a predicate. Kept as N <c>EXISTS</c> on
    /// purpose: with the (owner, TagId) key and the TagId index Postgres plans them as semi-joins and can start
    /// from the rarest tag, where a correlated <c>COUNT(...) = n</c> would aggregate per row.
    /// </para>
    /// </summary>
    public static IEnumerable<Expression<Func<TOwner, bool>>> CarryingAll<TOwner, TLink>(
        Expression<Func<TOwner, IEnumerable<TLink>>> tags,
        IEnumerable<Guid>? ids)
        where TLink : TagLink
    {
        foreach (var tagId in Normalize(ids))
        {
            // Built from a lambda that closes over a local, so the provider sends the id as a parameter
            // rather than inlining it as a constant.
            var id = tagId;
            Expression<Func<TLink, bool>> carries = link => link.TagId == id;
            var any = Expression.Call(typeof(Enumerable), nameof(Enumerable.Any), [typeof(TLink)], tags.Body, carries);
            yield return Expression.Lambda<Func<TOwner, bool>>(any, tags.Parameters);
        }
    }
}
