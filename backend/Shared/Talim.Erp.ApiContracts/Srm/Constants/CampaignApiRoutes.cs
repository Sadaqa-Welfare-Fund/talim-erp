namespace Talim.Erp.ApiContracts.Srm.Constants;

/// <summary>Centralized API route constants for the Campaign module. Shared by backend endpoints and clients.</summary>
public static class CampaignApiRoutes
{
    public const string Base = "/api/campaigns";
    public const string Create = Base;

    /// <summary>The id segment is constrained to a Guid so a literal sibling under <see cref="Base"/> — such as
    /// <see cref="Statistics"/> — can never be routed here as an id. Literal segments already outrank route
    /// parameters in ASP.NET Core, so this changes no behaviour today; it moves the guarantee from a precedence
    /// rule into the template, where it is visible.</summary>
    public const string Get = $"{Base}/{{id:guid}}";
    public const string List = Base;
    public const string Update = $"{Base}/{{id:guid}}";

    /// <summary>The campaign counts behind the list header: the total and the split by status. A sibling of
    /// <see cref="List"/>, not a variant of it — statistics describes the whole filtered set rather than a page,
    /// and takes the list's filters minus paging and minus status, which is the axis it partitions by.</summary>
    public const string Statistics = $"{Base}/statistics";

    /// <summary>Lifecycle is a guarded state machine, so it moves through its own endpoint rather than
    /// travelling as a field on <see cref="Update"/>, where a status echoed back from a read and never touched
    /// would revive a state by accident.</summary>
    public const string ChangeStatus = $"{Base}/{{id:guid}}/status";

    /// <summary>The campaign's tag set, replaced whole. Its own endpoint so the details tags card never resends the
    /// record through <see cref="Update"/>, whose full replace would clear any field the echo got wrong.</summary>
    public const string SetTags = $"{Base}/{{id:guid}}/tags";

    /// <summary>The campaign's activity log — a paged, newest-first timeline of the domain events it raised.</summary>
    public const string Activity = $"{Base}/{{id:guid}}/activity";
}
