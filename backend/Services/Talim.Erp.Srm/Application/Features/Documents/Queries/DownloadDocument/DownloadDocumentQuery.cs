using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Srm.Application.Features.Documents.Queries.DownloadDocument;

/// <summary>
/// Fetches a document's stored bytes, addressed by the <em>document's</em> id.
/// <para>
/// There is deliberately no storage-key overload. The key is resolved here, from the row, and never travels: a
/// query that accepted one would put a client-supplied path into the read path, which is exactly the traversal
/// surface routing by id removes.
/// </para>
/// </summary>
public sealed record DownloadDocumentQuery(Guid Id) : IRequest<Result<DocumentContent>>;

/// <summary>
/// A document's bytes ready to stream back, plus what the response needs to describe them.
/// <para>
/// Not a serialisable DTO — it carries an open, forward-only stream that the endpoint writes straight to the
/// response body. <see cref="OriginalFileName"/> is here so the download can suggest the name the file arrived
/// with; it is display data, and never had anything to do with where the bytes were stored.
/// </para>
/// </summary>
public sealed record DocumentContent(Stream Content, string ContentType, string OriginalFileName);
