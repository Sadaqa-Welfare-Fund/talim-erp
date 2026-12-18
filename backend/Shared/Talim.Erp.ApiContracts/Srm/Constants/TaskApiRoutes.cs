namespace Talim.Erp.ApiContracts.Srm.Constants;

/// <summary>Centralized API route constants for the Task module. "Task" outward, <c>TaskItem</c> only as the
/// domain class name — <c>System.Threading.Tasks.Task</c> owns the short name in C#.</summary>
public static class TaskApiRoutes
{
    public const string Base = "/api/tasks";
    public const string Create = Base;

    /// <summary>The id segment is constrained to a Guid so a literal sibling under <see cref="Base"/> — such as
    /// <see cref="Statistics"/> — can never be routed here as an id. Literal segments already outrank route
    /// parameters in ASP.NET Core, so this changes no behaviour today; it moves the guarantee into the template,
    /// where it is visible. Build a task URL from <see cref="Base"/> and the id, never by substituting into this
    /// template — the constraint makes a placeholder replace match nothing.</summary>
    public const string Get = $"{Base}/{{id:guid}}";
    public const string List = Base;
    public const string Update = $"{Base}/{{id:guid}}";

    /// <summary>The board counts behind the list header: totals, the blocked and overdue scalars, four partitions
    /// (status, priority, type, owner kind) and the tag tally. A sibling of <see cref="List"/>, not a variant of
    /// it — statistics describe the module's whole set and take no parameters.</summary>
    public const string Statistics = $"{Base}/statistics";

    // Single status router — names the target status, routes to the matching guarded transition (actor from the
    // current-user context). Start | Complete | Cancel; Pending is not a reachable target.
    public const string ChangeStatus = $"{Base}/{{id:guid}}/status";

    // The impediment axis, orthogonal to the status machine. One flag endpoint: isBlocked true blocks (optional
    // reason), false unblocks. Its own route rather than a status target, the way ProjectApiRoutes.Pause is.
    public const string Block = $"{Base}/{{id:guid}}/block";

    public const string Activity = $"{Base}/{{id:guid}}/activity";
}
