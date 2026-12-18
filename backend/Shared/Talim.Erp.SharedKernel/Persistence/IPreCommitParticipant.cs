using Microsoft.EntityFrameworkCore;

namespace Talim.Erp.SharedKernel.Persistence;

/// <summary>
/// Work that must join the command's transaction after every staged write and domain event is flushed,
/// and before commit. Runs on the single dirty module context; must not stage tracked changes.
/// </summary>
public interface IPreCommitParticipant
{
    /// <summary>
    /// Invoked once per committed command, inside its open transaction, after the last save.
    /// </summary>
    /// <param name="context">
    /// The single dirty module context of the command — it can belong to ANY module, so a participant must
    /// filter on the context type it serves and return immediately otherwise. An exception thrown here rolls
    /// the whole command back.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    ValueTask BeforeCommitAsync(DbContext context, CancellationToken cancellationToken);
}
