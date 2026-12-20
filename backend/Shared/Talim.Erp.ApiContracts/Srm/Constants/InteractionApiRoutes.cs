namespace Talim.Erp.ApiContracts.Srm.Constants;

/// <summary>Centralized API route constants for the system-wide interaction feed.
/// <para>
/// One route, and read-only: the feed writes nothing and owns no rows — it reads the activity the modules
/// already record. There is no <c>Get</c> for a single interaction either, and the absence is deliberate rather
/// than pending: a feed item is the whole of what is recorded, so a single-read route would return exactly what
/// the list already carries.
/// </para>
/// <para>
/// Under its own path rather than beneath any module's, because it belongs to none of them. Naming it after one
/// would make the others look like guests in it.
/// </para></summary>
public static class InteractionApiRoutes
{
    public const string Base = "/api/interactions";

    /// <summary>The action codes the activity logs hold, each naming the entity types that record it.
    /// <para>
    /// A sibling of <see cref="List"/> rather than a variant: it takes no parameters and describes the
    /// vocabulary, not the feed in view. It exists so an action filter can offer values that exist — the codes
    /// are PascalCase identifiers no user would type, and a list held in the client would drift the first time a
    /// module records something new.
    /// </para></summary>
    public const string Actions = $"{Base}/actions";

    /// <summary>The feed, paged and newest-first. Narrowed by <c>?entityTypes=</c>, <c>?from=</c>, <c>?to=</c>,
    /// <c>?actorUserId=</c> and <c>?action=</c>, all optional and combinable.</summary>
    public const string List = Base;
}
