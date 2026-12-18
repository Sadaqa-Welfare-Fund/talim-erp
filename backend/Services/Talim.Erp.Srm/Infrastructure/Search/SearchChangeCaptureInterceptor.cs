using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Search;

/// <summary>
/// Records which searchable records a unit of work touches, so the pre-commit projection can rewrite exactly
/// their <c>SearchDocuments</c> rows inside the same transaction.
/// <para>
/// Stateless and safe as a singleton: the pending set lives on the <see cref="SrmDbContext"/> instance that
/// produced it (<see cref="SrmDbContext.PendingSearchKeys"/>), never here. It must be attached to the SRM context
/// only, never registered as a global <c>IInterceptor</c>.
/// </para>
/// <list type="bullet">
///   <item><c>SavingChanges</c> resolves every Added/Modified/Deleted entry through <see cref="SearchableTypeMap"/>
///   and refuses a searchable write made outside a transaction — before anything is written. It fires for every
///   save in <c>TransactionBehavior</c>'s drain loop, so writes made by domain-event handlers are captured too.</item>
///   <item><c>TransactionStarted</c> and <c>TransactionUsed</c> clear the set, so a unit of work never inherits keys from one that rolled
///   back.</item>
///   <item><c>TransactionCommitting</c> refuses to commit while keys are still pending: the projection participant
///   drains the set, and a commit that would skip it is a bug, not a state to tolerate.</item>
/// </list>
/// </summary>
public sealed class SearchChangeCaptureInterceptor : ISaveChangesInterceptor, IDbTransactionInterceptor
{
    internal const string NoTransactionMessage = "SRM writes must run inside TransactionBehavior";

    public InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Capture(eventData.Context);
        return result;
    }

    public ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Capture(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public DbTransaction TransactionStarted(
        DbConnection connection, TransactionEndEventData eventData, DbTransaction result)
    {
        Clear(eventData.Context);
        return result;
    }

    public ValueTask<DbTransaction> TransactionStartedAsync(
        DbConnection connection,
        TransactionEndEventData eventData,
        DbTransaction result,
        CancellationToken cancellationToken = default)
    {
        Clear(eventData.Context);
        return ValueTask.FromResult(result);
    }

    /// <summary>Joining an external transaction (<c>UseTransaction</c>) starts a unit of work just like
    /// <c>BeginTransaction</c>, so it gets the same clean set.</summary>
    public DbTransaction TransactionUsed(
        DbConnection connection, TransactionEventData eventData, DbTransaction result)
    {
        Clear(eventData.Context);
        return result;
    }

    public ValueTask<DbTransaction> TransactionUsedAsync(
        DbConnection connection,
        TransactionEventData eventData,
        DbTransaction result,
        CancellationToken cancellationToken = default)
    {
        Clear(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public InterceptionResult TransactionCommitting(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result)
    {
        EnsureNothingPending(eventData.Context);
        return result;
    }

    public ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction,
        TransactionEventData eventData,
        InterceptionResult result,
        CancellationToken cancellationToken = default)
    {
        EnsureNothingPending(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private static void Capture(DbContext? context)
    {
        if (context is not SrmDbContext srm)
        {
            return;
        }

        var keys = new HashSet<SearchKey>();
        foreach (var entry in srm.ChangeTracker.Entries())
        {
            if (entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                && SearchableTypeMap.TryResolve(entry, out var key))
            {
                keys.Add(key);
            }
        }

        if (keys.Count == 0)
        {
            return;
        }

        if (srm.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(NoTransactionMessage);
        }

        srm.PendingSearchKeys.UnionWith(keys);
    }

    private static void Clear(DbContext? context)
    {
        if (context is SrmDbContext srm)
        {
            srm.PendingSearchKeys.Clear();
        }
    }

    private static void EnsureNothingPending(DbContext? context)
    {
        if (context is SrmDbContext { PendingSearchKeys.Count: > 0 } srm)
        {
            throw new InvalidOperationException(
                $"SRM transaction is committing with {srm.PendingSearchKeys.Count} search key(s) still pending; "
                + "the search projection must run before commit.");
        }
    }
}
