using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;

namespace Talim.Erp.Srm.Domain.Tasks.Specifications;

/// <summary>
/// Loads one task whole: the root plus its tag link rows.
/// <para>
/// The <c>Include</c> is not an optimisation — it is what keeps a full-replace write honest. The inherited
/// <c>GetByIdAsync</c> resolves to <c>FindAsync</c>, a primary-key lookup that never loads a navigation: a task
/// fetched that way presents an empty tag set, and a caller reading it back would report an untagged task. The
/// same trap <c>ContactByIdSpecification</c> documents.
/// </para>
/// </summary>
public sealed class TaskByIdSpecification : Specification<TaskItem>, ISingleResultSpecification<TaskItem>
{
    public TaskByIdSpecification(Guid id) =>
        Query.Where(t => t.Id == id)
            .Include(t => t.Tags);
}
