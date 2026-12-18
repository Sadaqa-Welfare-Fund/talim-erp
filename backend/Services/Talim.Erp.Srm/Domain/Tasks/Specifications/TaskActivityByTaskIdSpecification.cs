using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;

namespace Talim.Erp.Srm.Domain.Tasks.Specifications;

/// <summary>
/// A task's activity log, newest first, paged. Criteria + ordering are shared by the page and the count
/// (Ardalis <c>CountAsync</c> evaluates criteria-only), so the total reflects the whole log for the task, not
/// the page window. Read-only projection — the log is never mutated through this query.
/// </summary>
public sealed class TaskActivityByTaskIdSpecification : Specification<TaskActivityLog>
{
    public TaskActivityByTaskIdSpecification(Guid taskId, int pageNumber, int pageSize)
    {
        Query
            .Where(log => log.TaskId == taskId)
            // Newest first, then id as a tiebreak. An activity log is the worst case for a colliding sort
            // key: entries written in one transaction carry the same OccurredOnUtc exactly, so without the
            // tiebreak they have no defined relative order and offset paging can show one entry on two pages
            // while another never appears. `paged-query-ordering`.
            .OrderByDescending(log => log.OccurredOnUtc)
            .ThenByDescending(log => log.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .AsNoTracking();
    }
}
