using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Projects.Aggregates;

namespace Talim.Erp.Srm.Domain.Projects.Specifications;

/// <summary>
/// Loads one project whole: the root plus its tag link rows.
/// <para>
/// The <c>Include</c> is what keeps a full-replace write honest. The inherited <c>GetByIdAsync</c> resolves to
/// <c>FindAsync</c>, which never loads a navigation: the tag write diffs against what is held, so a project
/// loaded without its tags would re-insert every kept tag (a duplicate key) and would fail rule A on a retired
/// tag it already carries. Reads need it too, or the response would name no tags.
/// </para>
/// <para>
/// The <c>Include</c> here is Ardalis.Specification's, not EF's, so the Domain layer names no persistence type.
/// </para>
/// </summary>
public sealed class ProjectByIdSpecification : Specification<Project>, ISingleResultSpecification<Project>
{
    public ProjectByIdSpecification(Guid id) =>
        Query.Where(p => p.Id == id)
            .Include(p => p.Tags);
}
