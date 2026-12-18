namespace Talim.Erp.Identity.Application.Features.Authorization;

/// <summary>One entry of a user's role assignment history.</summary>
public sealed record UserRoleHistoryDto(
    string RoleKey,
    string Action,
    Guid? ActorUserId,
    DateTimeOffset OccurredUtc);
