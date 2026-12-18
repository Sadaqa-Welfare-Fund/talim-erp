using Microsoft.Extensions.Logging;
using Talim.Erp.SharedKernel.Identity;

namespace Talim.Erp.Srm.Application.Common;

/// <summary>
/// Turns a page of audit stamps into named actors, through the cross-module seam this module uses for every
/// user it references.
/// <para>
/// <strong>A stamp is read by its contract, not by its shape.</strong> <c>CreatedBy</c> holds the canonical
/// local user UUID or nothing: <c>HttpContextCurrentUserProvider</c> returns
/// <c>ICurrentUserContext.LocalUserId</c>, resolved once per request from the IdP subject, and nothing else
/// writes the column. So a value that does not parse is a data anomaly rather than a second supported format,
/// and it is logged and dropped instead of guessed at. That distinction is not theoretical here —
/// <c>InAppNotificationChannel</c> carries the post-mortem of trying it the other way: Keycloak subjects are
/// themselves GUID-formatted, so a parse cannot tell an external subject from a local id, and the heuristic
/// mis-routed exactly the callers it existed to serve.
/// </para>
/// </summary>
public sealed class ActivityActorNameResolver(
    IUserDisplayNameDirectory users,
    ILogger<ActivityActorNameResolver> logger) : IActivityActorNameResolver
{
    private readonly IUserDisplayNameDirectory _users = users;
    private readonly ILogger<ActivityActorNameResolver> _logger = logger;

    public async Task<ActivityActorNames> ResolveForListAsync(
        IEnumerable<string?> auditStamps, CancellationToken cancellationToken)
    {
        var ids = new HashSet<Guid>();
        foreach (var stamp in auditStamps)
        {
            if (string.IsNullOrWhiteSpace(stamp))
            {
                // Ordinary, not an anomaly: a row written outside an HTTP request, or by a caller whose IdP
                // subject the local mirror had not yet seen, carries no stamp. Silent on purpose — logging it
                // would put a line in the log for every such row on every page.
                continue;
            }

            if (Guid.TryParse(stamp, out var id))
            {
                ids.Add(id);
                continue;
            }

            _logger.LogWarning(
                "Activity row carries an audit stamp '{AuditStamp}' that is not a local user id; the row will "
                + "read with no actor. Stamps are written by ICurrentUserProvider and hold a local user UUID "
                + "or nothing, so this value did not come from the usual write path.",
                stamp);
        }

        // A page whose rows were all written without a user context asks the seam nothing. Not a
        // micro-optimisation: an activity tab on a freshly seeded environment is exactly that page.
        if (ids.Count == 0)
        {
            return ActivityActorNames.Empty;
        }

        // One call for the page. The seam takes a set precisely so a list costs one lookup rather than one per
        // row, and it does not filter by active state — a row written by somebody who has since left still
        // reads with their name, which is the point of keeping the record.
        var names = await _users.GetDisplayNamesAsync(ids, cancellationToken);

        return ActivityActorNames.From(names);
    }
}
