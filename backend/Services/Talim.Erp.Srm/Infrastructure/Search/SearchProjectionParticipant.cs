using Microsoft.EntityFrameworkCore;
using Talim.Erp.SharedKernel.Persistence;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Search;

/// <summary>
/// Projects the searchable records a unit of work touched into <c>SearchDocuments</c>, inside the command's own
/// transaction, after every staged write and domain-event write has been flushed and before commit — so the index
/// commits or rolls back with the data and is never behind it.
/// <para>
/// The keys come from <see cref="SrmDbContext.PendingSearchKeys"/>, filled by
/// <see cref="SearchChangeCaptureInterceptor"/>. They are drained before projecting, which is what lets the
/// interceptor's commit guard pass. Any other module's context is left alone.
/// </para>
/// </summary>
public sealed class SearchProjectionParticipant : IPreCommitParticipant
{
    public async ValueTask BeforeCommitAsync(DbContext context, CancellationToken cancellationToken)
    {
        if (context is not SrmDbContext srm || srm.PendingSearchKeys.Count == 0)
        {
            return;
        }

        var keys = srm.PendingSearchKeys.ToArray();
        srm.PendingSearchKeys.Clear();

        await SearchProjector.ProjectAsync(srm.Database, keys, cancellationToken);
    }
}
