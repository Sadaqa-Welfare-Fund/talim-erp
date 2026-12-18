namespace Talim.Erp.SharedKernel.Storage;

/// <summary>
/// Binary content ready to be served back: the bytes and the type to serve them with. Returned together because
/// a stream alone cannot be served correctly — a caller that had to re-derive the type from the storage key
/// would discard whatever its own upload-time sniffing established.
/// </summary>
public sealed record StoredFile(Stream Content, string ContentType);

/// <summary>
/// Abstraction for binary file upload/download (documents, logos, generated reports, etc.), shared across
/// modules. Each consumer names its own container; the storage key inside it is generated here.
/// <para>
/// <strong>Deliberately narrow.</strong> This layer stores bytes and hands them back. It does not sniff content
/// types, cap sizes, compress, or decide which types are acceptable — those are per-consumer policy and differ
/// between them (a document module accepting PDF and DOCX has nothing in common with an avatar module accepting
/// only images). The consumer decides, then calls in with the answer.
/// </para>
/// </summary>
public interface IFileStorageService
{
    /// <summary>
    /// Uploads <paramref name="content"/> and returns the storage key it was stored under.
    /// <para>
    /// The key is generated here, in full, and <strong>no part of it derives from client input</strong> — not a
    /// file name, not an extension, not an id the caller chose. That is what makes path traversal impossible by
    /// construction rather than by validation: a key the client cannot influence cannot be crafted to address
    /// another blob. There is deliberately no <c>fileName</c> parameter; the name a user gave the file is data
    /// for the consumer to keep in its own column and show back, never a path segment.
    /// </para>
    /// <para>
    /// <paramref name="contentType"/> is recorded on the blob so a later <see cref="DownloadAsync"/> can serve
    /// the bytes with the type they were stored under. It must be the type the caller <em>determined</em> (by
    /// sniffing the leading bytes), never the one a client claimed in a multipart header.
    /// </para>
    /// </summary>
    Task<string> UploadAsync(Stream content, string contentType, CancellationToken cancellationToken = default);

    /// <summary>
    /// Opens the blob at <paramref name="storageKey"/> for reading, or returns <c>null</c> when the key
    /// addresses no blob.
    /// <para>
    /// A missing blob is an expected outcome — a row can outlive the bytes it points at — so it is reported as
    /// <c>null</c> rather than raised, and a consumer answering 404 does not have to catch an exception to do it.
    /// </para>
    /// <para>
    /// The returned stream is forward-only: it is the network read, not a buffered copy, because materialising a
    /// whole blob would cost one full copy of it in memory per request. The consequence worth stating rather than
    /// discovering: range requests cannot be served from it, since a ranged read needs to seek.
    /// </para>
    /// </summary>
    Task<StoredFile?> DownloadAsync(string storageKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the blob at <paramref name="storageKey"/>. <strong>Idempotent</strong> — deleting a key that
    /// addresses nothing succeeds silently.
    /// <para>
    /// Idempotence is load-bearing, not a convenience. The two callers that need this method are both reacting
    /// to something they cannot fully observe: a write compensating for its own failure after the bytes were
    /// already stored, and a post-commit cleanup running after the record was removed. Requiring either to prove
    /// the blob exists first would add a round trip and a race.
    /// </para>
    /// </summary>
    Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default);
}
