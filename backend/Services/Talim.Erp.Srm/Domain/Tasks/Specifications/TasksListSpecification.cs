using System.Linq.Expressions;
using Ardalis.Specification;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.Srm.Domain.Common.Tags;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;

namespace Talim.Erp.Srm.Domain.Tasks.Specifications;

/// <summary>Paged + ordered spec for the tasks list: the search, the scalar filters, the owner and tag filters,
/// the due-date window and the overdue and live narrowings, plus ordering and the page window. Also serves the total
/// count — Ardalis <c>CountAsync</c> evaluates criteria-only, so counting with this spec ignores the paging and
/// reflects the filter. That shared evaluation is why the filters live here rather than in the repository: a
/// filter the count cannot see would make <c>totalCount</c> describe a different query than the page.</summary>
public sealed class TasksListSpecification : Specification<TaskItem>
{
    public TasksListSpecification(
        string? search,
        TaskItemStatus? status,
        TaskItemPriority? priority,
        bool? isBlocked,
        bool? overdueOnly,
        bool? liveOnly,
        DateTimeOffset nowUtc,
        IEnumerable<Guid>? assigneeUserIds,
        IEnumerable<Guid>? taskTypeIds,
        IEnumerable<Guid>? partnerIds,
        IEnumerable<Guid>? campaignIds,
        IEnumerable<Guid>? projectIds,
        IEnumerable<Guid>? contactIds,
        IEnumerable<Guid>? tagIds,
        DateOnly? dueFrom,
        DateOnly? dueTo,
        int pageNumber,
        int pageSize)
    {
        if (!string.IsNullOrWhiteSpace(search))
        {
            // Lower-case both sides for a case-insensitive match (LOWER(title) LIKE '%term%'). We stay on BCL
            // string methods rather than EF.Functions.ILike so the Domain spec keeps no EF/Npgsql dependency
            // (enforced by the Domain_layer_has_no_infrastructure_dependencies arch test).
            var term = search.Trim().ToLower();
            Query.Where(t => t.Title.ToLower().Contains(term));
        }

        // Scalar-column filters — SmartEnum columns translate directly.
        if (status is not null)
        {
            Query.Where(t => t.Status == status);
        }

        if (priority is not null)
        {
            Query.Where(t => t.Priority == priority);
        }

        // The block axis is a plain scalar filter, and it is deliberately independent of overdueOnly below: a
        // blocked task past its due date is still overdue, so asking for both narrows to the tasks that are
        // both rather than to none.
        if (isBlocked is not null)
        {
            Query.Where(t => t.IsBlocked == isBlocked);
        }

        // ── Reference filters ─────────────────────────────────────────────────
        // Every one of these is a scalar column — a task has one assignee, one type, and one owner — so the ids
        // WITHIN a filter OR, and must. ANDing two values of a single-valued column is unsatisfiable and would
        // return an empty page for every multi-value request, reading as a bug. Membership is the only
        // meaningful semantic. The tag filter below is the opposite case for the opposite reason.
        //
        // Assignee and type still AND with everything: a task really can be assigned to one person and be of one
        // type, so narrowing by both is a question with an answer.
        Membership(assigneeUserIds, ids => t => ids.Contains(t.AssigneeUserId));
        Membership(taskTypeIds, ids => t => ids.Contains(t.TaskTypeId));

        // The owner filters do NOT get one Where each. The same argument runs one level up: the four owner
        // columns are one owner expressed four ways, held to exactly one non-null by
        // TaskItem.RequireExactlyOneOwner — on create and on edit alike. Separate Where clauses would AND them,
        // asking for a task with two owners, which is unsatisfiable for every row, so `partnerIds=A&
        // contactIds=B` came back empty whatever the data.
        var ownerMatch = OwnerFilter.AnyNamedKind<TaskItem>(
            (partnerIds, ids => t => t.PartnerId != null && ids.Contains(t.PartnerId.Value)),
            (campaignIds, ids => t => t.CampaignId != null && ids.Contains(t.CampaignId.Value)),
            (projectIds, ids => t => t.ProjectId != null && ids.Contains(t.ProjectId.Value)),
            (contactIds, ids => t => t.ContactId != null && ids.Contains(t.ContactId.Value)));

        if (ownerMatch is not null)
        {
            // One Where, so the disjunction stays intact and the group as a whole ANDs with the filters around
            // it — the tag conjunction below included, which keeps narrowing on its own terms.
            Query.Where(ownerMatch);
        }

        // Tags are many, so each id gets its own EXISTS over the link table and they AND: supplying two tag ids
        // asks for a task carrying both, so every id added can only narrow. One `IN` would be OR — a different
        // question. Reaching the rows at all is what the read-only link navigation is for; the id accessor
        // projects in memory and cannot be part of a predicate. The conjunction is the shared one (TagLinks), so
        // every tagged list filters the same way.
        foreach (var carriesTag in TagLinks.CarryingAll<TaskItem, TaskTag>(t => t.Tags, tagIds))
        {
            Query.Where(carriesTag);
        }

        // The due window is named in days and stored as instants, so each bound is expanded before it is
        // compared. The upper bound is the *next* day's midnight tested with `<`, not the named day's midnight
        // tested with `<=` — the latter matched only 00:00:00.000, which made "due today" (dueFrom == dueTo)
        // return an empty page while looking like a working filter. `list-date-windows` states the rule; the
        // reasoning for half-open over an inclusive end-of-day is on DayWindow itself.
        //
        // Both instants are hoisted into locals: an expression tree capturing the method call would push
        // DayWindow into the SQL translation instead of the value it computed.
        var dueFromUtc = DayWindow.StartOfDayUtc(dueFrom);
        if (dueFromUtc is not null)
        {
            Query.Where(t => t.DueAt >= dueFromUtc);
        }

        var dueToUtc = DayWindow.EndOfDayExclusiveUtc(dueTo);
        if (dueToUtc is not null)
        {
            Query.Where(t => t.DueAt < dueToUtc);
        }

        if (overdueOnly == true)
        {
            Query.Where(OverduePredicate(nowUtc));
        }

        // Narrows like every other filter, so beside a terminal status it matches nothing — the honest answer to
        // a contradictory question, not an error. Beside overdueOnly it changes nothing: that rule already
        // excludes the terminal statuses.
        if (liveOnly == true)
        {
            Query.Where(TaskItem.Live);
        }

        Query
            // The rows are loaded because the list names each task's tags, not because the tag filter needs
            // them — that filter is an EXISTS and touches no row. Paging stays correct with a collection
            // include: EF applies Skip/Take to the root and joins the links to the page it selected.
            .Include(t => t.Tags)
            // Due date, then id. The tiebreak is not decoration: due dates collide as a matter of course —
            // work is routinely due at the close of the same day — and rows sharing an ordering value have no
            // defined relative order, so paging by offset can return one on two pages and another on none.
            // Nothing fails when it happens: both pages are the right size and the missing row is
            // indistinguishable from one that does not exist. `paged-query-ordering` states the rule.
            .OrderBy(t => t.DueAt)
            .ThenBy(t => t.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            // Read-only projection — the list result is mapped to a DTO and never mutated, so we skip change
            // tracking. AsNoTracking here is the Ardalis.Specification builder extension (not EF directly), so
            // the Domain spec keeps no infrastructure dependency.
            .AsNoTracking();
    }

    /// <summary>
    /// The overdue rule as something EF can translate — <see cref="TaskItem.OverdueAsOf"/>, unchanged.
    /// <para>
    /// It used to restate the rule here, because a method call on the entity has no SQL translation, and a parity
    /// test kept the copy honest. The aggregate now owns one expression that both readers take, so this is a
    /// named entry point rather than a second definition. Keep it that way: inlining the conditions back into
    /// this method would recreate the duplication the parity test exists to notice.
    /// </para>
    /// <para>
    /// Exposed rather than used only inside the constructor so a test can drive it and the aggregate's method
    /// over the same fixtures.
    /// </para>
    /// </summary>
    public static Expression<Func<TaskItem, bool>> OverduePredicate(DateTimeOffset nowUtc) =>
        TaskItem.OverdueAsOf(nowUtc);

    private void Membership(IEnumerable<Guid>? ids, Func<List<Guid>, Expression<Func<TaskItem, bool>>> build)
    {
        var set = NonEmpty(ids);
        if (set.Count > 0)
        {
            Query.Where(build(set));
        }
    }

    /// <summary>An empty id is not a reference: drop it rather than reject it. This is a filter, not a write.</summary>
    private static List<Guid> NonEmpty(IEnumerable<Guid>? ids) => OwnerFilter.NonEmpty(ids);
}
