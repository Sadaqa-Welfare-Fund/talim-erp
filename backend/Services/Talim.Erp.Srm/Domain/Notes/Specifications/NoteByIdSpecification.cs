using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Notes.Aggregates;

namespace Talim.Erp.Srm.Domain.Notes.Specifications;

/// <summary>
/// Loads one note by its id. There is no <c>Include</c>: the one read through here is retraction, which needs
/// no tags, and the tag links survive a retraction whether loaded or not (the mapping is
/// <c>ClientNoAction</c>). So this file exists for one reason only, and it is the whole reason it is worth having.
/// <para>
/// The inherited <c>GetByIdAsync</c> resolves to EF's <c>FindAsync</c>, a primary-key lookup that consults the
/// change tracker before it queries. How that composes with a global soft-delete filter is a property of the
/// persistence framework, not a decision this module made — and <see cref="Note"/> is the first
/// <c>ISoftDelete</c> in SRM, so nothing here has exercised it. A specification is a plain LINQ query, so the
/// filter applies, always.
/// </para>
/// <para>
/// What that buys: retracting an already-retracted note is a deterministic <c>404</c>, because a retracted note
/// does not exist as far as any read is concerned. That is the behaviour the capability states, and this is
/// what makes it defined rather than inherited.
/// </para>
/// </summary>
public sealed class NoteByIdSpecification : Specification<Note>, ISingleResultSpecification<Note>
{
    public NoteByIdSpecification(Guid id) => Query.Where(n => n.Id == id);
}
