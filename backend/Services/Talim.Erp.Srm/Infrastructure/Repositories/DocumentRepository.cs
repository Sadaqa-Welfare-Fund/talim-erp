using Ardalis.SmartEnum;
using Microsoft.EntityFrameworkCore;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Documents.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Enums;
using Talim.Erp.Srm.Domain.Documents.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

/// <summary>Bespoke Document repository (AGENTS.md rule #4). <c>DeleteAsync</c> is inherited and needs no
/// override: it stages a <c>Remove()</c>, <c>TransactionBehavior</c> commits, and <c>SoftDeleteInterceptor</c>
/// turns the delete into an update — the row is never removed. The stored bytes are a separate concern, deleted
/// after that commit through post-commit actions.</summary>
public sealed class DocumentRepository : EfRepository<SrmDbContext, Document>, IDocumentRepository
{
    private readonly SrmDbContext _dbContext;

    /// <summary>Written out rather than as a primary constructor: the context is both handed to the base
    /// repository and held here for the statistics aggregates, and capturing a primary-constructor parameter that
    /// is also passed to the base is CS9107 — an error under warnings-as-errors.</summary>
    public DocumentRepository(SrmDbContext dbContext) : base(dbContext) => _dbContext = dbContext;

    public Task<Document?> GetVisibleByIdAsync(Guid id, CancellationToken cancellationToken) =>
        FirstOrDefaultAsync(new DocumentByIdSpecification(id), cancellationToken);

    public async Task<IReadOnlyList<Document>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken) =>
        await ListAsync(new DocumentsByIdsSpecification(ids), cancellationToken);

    public async Task<DocumentStatisticCounts> GetStatisticsAsync(CancellationToken cancellationToken)
    {
        // The count and the weight share one scan: grouping on a constant collapses the table to a single row.
        // An empty library produces no group at all, hence the null fallback. The sum accumulates in long — the
        // column is one, and a few thousand files pass int in a day.
        var scalars = await _dbContext.Documents
            .GroupBy(_ => 1)
            .Select(g => new { Total = g.Count(), TotalSizeBytes = g.Sum(d => d.SizeBytes) })
            .FirstOrDefaultAsync(cancellationToken);

        var byType = await CountByAsync(d => d.DocumentTypeId, cancellationToken);

        // Content type groups on the stored string. There is no catalogue to resolve it against and none is
        // wanted: the values are whatever the upload sniffer produced, so the response carries them as they are
        // and leaves any friendlier label to the client.
        var byContentType = await CountByAsync(d => d.ContentType, cancellationToken);

        var byOwnerKind = await CountByOwnerKindAsync(cancellationToken);

        // The one place in this module that steps outside the global soft-delete filter, and the only one there
        // should ever be. A deleted document is invisible to every read — including the total above, which is the
        // point — so counting them at all means asking for the rows the filter hides. Reported beside the total,
        // never inside it, and contributing nothing to the size sum.
        var deleted = await _dbContext.Documents
            .IgnoreQueryFilters()
            .CountAsync(d => d.IsDeleted, cancellationToken);

        return new DocumentStatisticCounts(
            scalars?.Total ?? 0,
            deleted,
            scalars?.TotalSizeBytes ?? 0,
            byType,
            byContentType,
            byOwnerKind);
    }

    /// <summary>
    /// The derived owner-kind partition: a database-side CASE over the five reference columns, one of which the
    /// aggregate guarantees is set. The bucket keys come from <see cref="DocumentOwnerKind"/> rather than string
    /// literals, hoisted into locals so EF sends them as parameters — the enum owns the names, and a rename
    /// cannot leave this projecting keys the handler no longer recognises.
    /// </summary>
    private async Task<Dictionary<DocumentOwnerKind, int>> CountByOwnerKindAsync(
        CancellationToken cancellationToken)
    {
        var partner = DocumentOwnerKind.Partner.Name;
        var campaign = DocumentOwnerKind.Campaign.Name;
        var project = DocumentOwnerKind.Project.Name;
        var contact = DocumentOwnerKind.Contact.Name;
        var task = DocumentOwnerKind.Task.Name;

        var counts = await _dbContext.Documents
            .GroupBy(d =>
                d.PartnerId != null ? partner
                : d.CampaignId != null ? campaign
                : d.ProjectId != null ? project
                : d.ContactId != null ? contact
                : task)
            .Select(g => new { Kind = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return counts.ToDictionary(x => SmartEnum<DocumentOwnerKind>.FromName(x.Kind), x => x.Count);
    }

    /// <summary>One partition: group every visible document by a single-valued property and count. Only the
    /// values with rows come back — seeding belongs to the response, not to the query.</summary>
    private Task<Dictionary<TKey, int>> CountByAsync<TKey>(
        System.Linq.Expressions.Expression<Func<Document, TKey>> axis, CancellationToken cancellationToken)
        where TKey : notnull =>
        _dbContext.Documents
            .GroupBy(axis)
            .Select(g => new { Value = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Value, x => x.Count, cancellationToken);
}
