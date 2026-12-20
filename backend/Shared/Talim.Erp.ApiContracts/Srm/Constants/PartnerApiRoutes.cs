namespace Talim.Erp.ApiContracts.Srm.Constants;

/// <summary>Centralized API route constants for the Partner module. Shared by backend endpoints and clients.</summary>
public static class PartnerApiRoutes
{
    public const string Base = "/api/partners";
    public const string Create = Base;

    /// <summary>The id segment is constrained to a Guid so a literal sibling under <see cref="Base"/> — such as
    /// <see cref="Statistics"/> — can never be routed here as an id. Literal segments already outrank route
    /// parameters in ASP.NET Core, so this changes no behaviour today; it moves the guarantee into the template,
    /// where it is visible. Build a partner URL from <see cref="Base"/> and the id, never by substituting into
    /// this template — the constraint makes a placeholder replace match nothing.</summary>
    public const string Get = $"{Base}/{{id:guid}}";
    public const string List = Base;

    /// <summary>The partner counts behind the list header: totals, the governance scalars, the four partitions
    /// and the two multi-valued tallies. A sibling of <see cref="List"/>, not a variant of it — statistics
    /// describe the module's whole set and take no parameters.</summary>
    public const string Statistics = $"{Base}/statistics";
    public const string Update = $"{Base}/{{id:guid}}";
    public const string ChangeStatus = $"{Base}/{{id:guid}}/status";

    // Approval and MoU are acts — each records an actor and a moment, and a signed MoU cannot be unsigned —
    // so they keep their own endpoints rather than becoming fields on the assessment below.
    public const string Approval = $"{Base}/{{id:guid}}/approval";
    public const string Mou = $"{Base}/{{id:guid}}/mou";

    /// <summary>The assessment surface: risk level, recommendation summary, red flags, program-area
    /// judgements and due-diligence status. Full-replace, and disjoint from <see cref="Update"/>.</summary>
    public const string Compliance = $"{Base}/{{id:guid}}/compliance";

    /// <summary>Choose (or clear) the partner's primary contact — a discrete decision with its own ownership rule,
    /// kept off the profile update like approval/MoU/compliance.</summary>
    public const string PrimaryContact = $"{Base}/{{id:guid}}/primary-contact";

    /// <summary>The partner's tag set, replaced whole. Its own endpoint so the details tags card never resends the
    /// record through <see cref="Update"/>, whose full replace would clear any field the echo got wrong.</summary>
    public const string SetTags = $"{Base}/{{id:guid}}/tags";

    /// <summary>The partner's activity log — a paged, newest-first timeline of the domain events it raised.</summary>
    public const string Activity = $"{Base}/{{id:guid}}/activity";
}
