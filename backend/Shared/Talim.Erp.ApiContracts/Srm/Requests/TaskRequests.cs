namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>Creates a task. Exactly one of the four owner ids MUST be supplied — a task is work on something,
/// and one that names nothing is reachable from no screen that reads tasks. The status is absent by design — a
/// task is born Pending and moves only through its own status endpoint.</summary>
public sealed record CreateTaskRequest(
    string Title,
    DateTimeOffset DueAt,
    Guid? TaskTypeId,
    Guid? AssigneeUserId,
    string? Priority = null,
    string? Description = null,
    Guid? PartnerId = null,
    Guid? CampaignId = null,
    Guid? ProjectId = null,
    Guid? ContactId = null,
    IReadOnlyList<Guid>? TagIds = null);

/// <summary>Body for <c>PUT /api/tasks/{id}/status</c> — names the target status; the server routes it to the
/// matching guarded transition. The reason is stored when the target is Cancelled and ignored otherwise. The
/// acting user is never in the payload; it comes from the request context.</summary>
public sealed record ChangeTaskStatusRequest(string Status, string? Reason = null);

/// <summary>Body for <c>PUT /api/tasks/{id}/block</c> — flips the block flag. <c>IsBlocked = true</c> blocks
/// with an optional reason; <c>false</c> unblocks (reason ignored). Both directions are idempotent.</summary>
public sealed record SetTaskBlockRequest(bool IsBlocked, string? Reason = null);

/// <summary>Replaces a task's editable data in full. Omitting the tags clears them — this is a replace, not a
/// patch. The owner id is the exception, and not one: exactly one MUST be supplied, so omitting it is rejected
/// rather than detaching the task. Naming a different owner re-targets the task, which is the only way its
/// owner changes. The status and the blocked state are deliberately absent: they move only through their own
/// endpoints.</summary>
public sealed record UpdateTaskRequest(
    string Title,
    DateTimeOffset DueAt,
    Guid? TaskTypeId,
    Guid? AssigneeUserId,
    string? Priority = null,
    string? Description = null,
    Guid? PartnerId = null,
    Guid? CampaignId = null,
    Guid? ProjectId = null,
    Guid? ContactId = null,
    IReadOnlyList<Guid>? TagIds = null);
