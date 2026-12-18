using Ardalis.SmartEnum;
using Microsoft.EntityFrameworkCore;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Enums;
using Talim.Erp.Srm.Domain.Notes.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

/// <summary>Bespoke Note repository (AGENTS.md rule #4). <c>DeleteAsync</c> is inherited and needs no override:
/// it stages a <c>Remove()</c>, <c>TransactionBehavior</c> commits, and <c>SoftDeleteInterceptor</c> turns the
/// delete into an update — the row is never removed.</summary>
public sealed class NoteRepository : EfRepository<SrmDbContext, Note>, INoteRepository
{
    private readonly SrmDbContext _dbContext;

    /// <summary>Written out rather than as a primary constructor: the context is both handed to the base
    /// repository and held here for the statistics aggregates, and capturing a primary-constructor parameter that
    /// is also passed to the base is CS9107 — an error under warnings-as-errors.</summary>
    public NoteRepository(SrmDbContext dbContext) : base(dbContext) => _dbContext = dbContext;

    public Task<Note?> GetVisibleByIdAsync(Guid id, CancellationToken cancellationToken) =>
        FirstOrDefaultAsync(new NoteByIdSpecification(id), cancellationToken);

    public async Task<IReadOnlyList<Note>> ListByDocumentIdsAsync(
        IReadOnlyCollection<Guid> documentIds, CancellationToken cancellationToken) =>
        documentIds.Count == 0 ? [] : await ListAsync(new NotesByDocumentIdsSpecification(documentIds), cancellationToken);

    public async Task<NoteStatisticCounts> GetStatisticsAsync(CancellationToken cancellationToken)
    {
        // The owner-kind partition and the total come from the filtered set — the notes a list can show. Grouping
        // is a database-side CASE across the five reference columns, exactly one of which the aggregate
        // guarantees is set; the keys come from the SmartEnum rather than from string literals, hoisted into
        // locals so EF sends them as parameters, so a rename cannot leave this projecting keys the handler no
        // longer recognises.
        var partner = NoteOwnerKind.Partner.Name;
        var campaign = NoteOwnerKind.Campaign.Name;
        var project = NoteOwnerKind.Project.Name;
        var contact = NoteOwnerKind.Contact.Name;
        var task = NoteOwnerKind.Task.Name;

        var grouped = await _dbContext.Notes
            .GroupBy(n =>
                n.PartnerId != null ? partner
                : n.CampaignId != null ? campaign
                : n.ProjectId != null ? project
                : n.ContactId != null ? contact
                : task)
            .Select(g => new { Kind = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var byOwnerKind = grouped.ToDictionary(x => SmartEnum<NoteOwnerKind>.FromName(x.Kind), x => x.Count);

        // Total is summed from the partition rather than counted separately: one round-trip fewer, and
        // `sum(byOwnerKind) == total` holds by construction instead of by two queries agreeing.
        var total = byOwnerKind.Values.Sum();

        // The one place in this module that steps outside the global soft-delete filter, and the only one there
        // should ever be. A retracted note is invisible to every read — including the total above, which is the
        // point — so counting them at all means asking for the rows the filter hides. Reported beside the total,
        // never inside it: `total` describes what a list can show, and adding these two together asserts nothing.
        var retracted = await _dbContext.Notes
            .IgnoreQueryFilters()
            .CountAsync(n => n.IsDeleted, cancellationToken);

        return new NoteStatisticCounts(total, retracted, byOwnerKind);
    }
}
