using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Tasks.Queries.ListTasks;

public sealed record ListTasksQuery(
    int PageNumber = 1,
    int PageSize = 20,
    string? Search = null,
    string? Status = null,
    string? Priority = null,
    bool? Blocked = null,
    bool? OverdueOnly = null,
    IReadOnlyList<Guid>? AssigneeUserIds = null,
    IReadOnlyList<Guid>? TaskTypeIds = null,
    IReadOnlyList<Guid>? PartnerIds = null,
    IReadOnlyList<Guid>? CampaignIds = null,
    IReadOnlyList<Guid>? ProjectIds = null,
    IReadOnlyList<Guid>? ContactIds = null,
    IReadOnlyList<Guid>? TagIds = null,
    DateOnly? DueFrom = null,
    DateOnly? DueTo = null,
    bool? LiveOnly = null) : IRequest<Result<PaginationResult<TaskListItemDto>>>;
