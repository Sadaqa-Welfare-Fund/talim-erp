using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;

namespace Talim.Erp.Srm.Domain.Tasks.Specifications;

/// <summary>
/// Matches the tasks whose ids are in the given set — one lookup so a read referencing a task can name it
/// without a query per row.
/// <para>
/// Criteria-only, and deliberately so: <see cref="TaskByIdSpecification"/> includes the tag link rows because
/// its caller writes them back, and this one must not. Its caller resolves an { id, title } label for a page of
/// notes, and pulling every referenced task's tags to build that would be a join nobody asked for.
/// </para>
/// </summary>
public sealed class TasksByIdsSpecification : Specification<TaskItem>
{
    public TasksByIdsSpecification(IEnumerable<Guid> ids)
    {
        var set = ids.Distinct().ToHashSet();
        Query.Where(t => set.Contains(t.Id));
    }
}
