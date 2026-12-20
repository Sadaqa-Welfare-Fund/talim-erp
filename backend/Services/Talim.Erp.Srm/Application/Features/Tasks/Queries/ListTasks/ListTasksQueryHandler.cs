using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Tasks.Mappers;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Domain.Tasks.Specifications;

namespace Talim.Erp.Srm.Application.Features.Tasks.Queries.ListTasks;

public sealed class ListTasksQueryHandler(
    ITaskRepository repository, ITaskCatalogueNameResolver names, TimeProvider timeProvider)
    : IRequestHandler<ListTasksQuery, Result<PaginationResult<TaskListItemDto>>>
{
    public async ValueTask<Result<PaginationResult<TaskListItemDto>>> Handle(ListTasksQuery request, CancellationToken ct)
    {
        TaskItemStatus? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status)
            && !SmartEnum<TaskItemStatus>.TryFromName(request.Status, ignoreCase: true, out status))
        {
            return Invalid(nameof(request.Status), $"'{request.Status}' is not a valid TaskItemStatus.");
        }

        TaskItemPriority? priority = null;
        if (!string.IsNullOrWhiteSpace(request.Priority)
            && !SmartEnum<TaskItemPriority>.TryFromName(request.Priority, ignoreCase: true, out priority))
        {
            return Invalid(nameof(request.Priority), $"'{request.Priority}' is not a valid TaskItemPriority.");
        }

        // One clock reading serves both the overdue filter and the overdue flag on every row, so a task cannot
        // be filtered in as overdue and then reported as not.
        var nowUtc = timeProvider.GetUtcNow();

        var spec = new TasksListSpecification(
            request.Search, status, priority, request.Blocked, request.OverdueOnly, request.LiveOnly, nowUtc,
            request.AssigneeUserIds, request.TaskTypeIds,
            request.PartnerIds, request.CampaignIds, request.ProjectIds, request.ContactIds,
            request.TagIds, request.DueFrom, request.DueTo,
            request.PageNumber, request.PageSize);

        var tasks = await repository.ListAsync(spec, ct);
        var total = await repository.CountAsync(spec, ct);
        var referenceNames = await names.ResolveForListAsync(tasks, ct);

        IReadOnlyCollection<TaskListItemDto> items =
            tasks.Select(t => TaskMappers.ToListItemDto(t, referenceNames, nowUtc)).ToList();

        return Result<PaginationResult<TaskListItemDto>>.Success(
            new PaginationResult<TaskListItemDto>(items, total, request.PageNumber, request.PageSize));
    }

    private static Result<PaginationResult<TaskListItemDto>> Invalid(string identifier, string message) =>
        Result<PaginationResult<TaskListItemDto>>.Invalid(
            new ValidationError { Identifier = identifier, ErrorMessage = message });
}
