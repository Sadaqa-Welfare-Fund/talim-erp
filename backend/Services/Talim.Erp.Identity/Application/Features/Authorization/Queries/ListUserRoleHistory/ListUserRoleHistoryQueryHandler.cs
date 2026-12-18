using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Features.Authorization;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Queries.ListUserRoleHistory;

public sealed class ListUserRoleHistoryQueryHandler(IUserRoleAuditRepository auditRepository)
    : IRequestHandler<ListUserRoleHistoryQuery, Result<IReadOnlyList<UserRoleHistoryDto>>>
{
    private readonly IUserRoleAuditRepository _auditRepository = auditRepository;

    public async ValueTask<Result<IReadOnlyList<UserRoleHistoryDto>>> Handle(
        ListUserRoleHistoryQuery request, CancellationToken cancellationToken)
    {
        var entries = await _auditRepository.ListByUserIdAsync(request.UserId, cancellationToken);

        IReadOnlyList<UserRoleHistoryDto> dtos = entries
            .Select(e => new UserRoleHistoryDto(e.RoleKey, e.Action, e.ActorUserId, e.OccurredUtc))
            .ToList();

        return Result<IReadOnlyList<UserRoleHistoryDto>>.Success(dtos);
    }
}
