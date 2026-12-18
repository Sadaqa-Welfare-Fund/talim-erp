namespace Talim.Erp.ApiContracts.Srm.Constants;

/// <summary>Centralized API route constants for the Project module.</summary>
public static class ProjectApiRoutes
{
    public const string Base = "/api/projects";
    public const string Create = Base;

    /// <summary>The id segment is constrained to a Guid so a literal sibling under <see cref="Base"/> — such as
    /// <see cref="Statistics"/> — can never be routed here as an id. Literal segments already outrank route
    /// parameters in ASP.NET Core, so this changes no behaviour today; it moves the guarantee into the template,
    /// where it is visible. Build a project URL from <see cref="Base"/> and the id, never by substituting into
    /// this template — the constraint makes a placeholder replace match nothing.</summary>
    public const string Get = $"{Base}/{{id:guid}}";
    public const string List = Base;
    public const string Update = $"{Base}/{{id:guid}}";

    /// <summary>The portfolio counts behind the list header: totals, the paused and delayed scalars, the
    /// beneficiary and target sums, and four partitions. A sibling of <see cref="List"/>, not a variant of it —
    /// statistics describe the module's whole set and take no parameters.</summary>
    public const string Statistics = $"{Base}/statistics";

    // Single status router — names the target status, routes to the matching guarded transition (actor from the
    // current-user context). Reason required only when the target is Rejected.
    public const string ChangeStatus = $"{Base}/{{id:guid}}/status";

    // Health axis — an explicit pause, orthogonal to the status machine. One flag endpoint: isPaused true pauses
    // (optional reason), false resumes.
    public const string Pause = $"{Base}/{{id:guid}}/pause";

    /// <summary>The project's tag set, replaced whole. Its own endpoint so the details tags card never resends the
    /// record through <see cref="Update"/>, whose full replace would clear any field the echo got wrong.</summary>
    public const string SetTags = $"{Base}/{{id:guid}}/tags";

    public const string Activity = $"{Base}/{{id:guid}}/activity";

    /// <summary>The project's status transitions, oldest first, for the detail page's lifecycle stepper. Not a
    /// view of <see cref="Activity"/>: that is paged, newest first, and its descriptions are cut short.</summary>
    public const string Lifecycle = $"{Base}/{{id:guid}}/lifecycle";
}
