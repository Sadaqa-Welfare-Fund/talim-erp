using Talim.Erp.Identity.Application.Features.Authorization;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Queries.ListUserRoleHistory;

public sealed record ListUserRoleHistoryQuery(Guid UserId) : IRequest<Result<IReadOnlyList<UserRoleHistoryDto>>>;
