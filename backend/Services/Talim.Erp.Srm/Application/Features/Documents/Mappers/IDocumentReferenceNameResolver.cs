using Talim.Erp.Srm.Domain.Documents.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Documents.Mappers;

/// <summary>
/// Resolves the names behind a document's references, so a response can carry `{ id, name }` without the
/// aggregate ever knowing what a Partner, a DocumentType or an Identity user is.
/// </summary>
public interface IDocumentReferenceNameResolver
{
    /// <summary>The type, the uploader, and whichever one of partner, campaign, project, contact or task the
    /// document is filed against. They fold into the same id → name map — the ids come from different tables and
    /// cannot collide. The uploader is reached through a cross-module seam rather than a repository, this module
    /// having no table to read users from.</summary>
    /// <para><paramref name="includeNotes"/> is the caller's note permission, computed by the endpoint: false means
    /// the notes the document is on are neither looked up nor returned.</para>
    Task<DocumentReferenceNames> ResolveAsync(Document document, bool includeNotes, CancellationToken cancellationToken);

    /// <summary>
    /// The same references, for a whole page. Each costs one lookup for the page, never one per row: the ids
    /// collapse to the handful of distinct values in use.
    /// <para>
    /// A document names exactly one owner, so a single-row page gives exactly one of the five owner lookups work
    /// to do and the other four none. A reference no row in the page carries is not queried at all.
    /// </para>
    /// </summary>
    Task<DocumentReferenceNames> ResolveForListAsync(
        IEnumerable<Document> documents,
        bool includeNotes,
        CancellationToken cancellationToken);
}
