using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.Srm.Application.Features.Documents.Queries.DownloadDocument;

namespace Talim.Erp.Srm.Api.Endpoints.Documents;

/// <summary>
/// Builds the download response: the headers that make serving arbitrary uploaded bytes safe, plus the result
/// that streams them.
/// <para>
/// Extracted from the endpoint rather than inlined so it can be tested without an HTTP host. FastEndpoints
/// exposes <c>HttpContext</c> read-only and resolves it through framework plumbing, so an endpoint's headers are
/// otherwise only reachable through a full test server — and these four are the security surface of this
/// feature, not decoration. They deserve an assertion that does not depend on standing up a host.
/// </para>
/// </summary>
internal static class DocumentContentResponseWriter
{
    /// <summary>Twenty-four hours. A blob is written once under a key that is never reused, so the bytes behind
    /// a given document id never change.</summary>
    internal const string CacheControl = "private, max-age=86400";

    internal const string ContentTypeOptionsHeader = "X-Content-Type-Options";

    internal const string NoSniff = "nosniff";

    /// <summary>
    /// Stamps the response and returns the streaming result.
    /// <para>
    /// Three deliberate choices, each load-bearing:
    /// </para>
    /// <list type="bullet">
    ///   <item><c>private</c> caching — the bytes never change, but they rode in on an authenticated request and
    ///   must not land in a shared cache.</item>
    ///   <item><c>nosniff</c> — never let a browser reinterpret a crafted upload as markup or script. The sniffer
    ///   refused what it could recognise, but CSV is admitted on a text probe rather than a signature, and this
    ///   is what makes that admission safe.</item>
    ///   <item>a download name — which is what makes the response an <em>attachment</em> rather than something
    ///   the browser may render in this origin. Always, never conditionally: a partner document has no inline
    ///   preview case, so forcing the download removes the whole stored-XSS class at no cost.</item>
    /// </list>
    /// <para>
    /// Range processing stays off (the default). Storage hands back a forward-only network stream and a ranged
    /// read needs to seek.
    /// </para>
    /// </summary>
    internal static FileStreamHttpResult Write(HttpResponse response, DocumentContent content)
    {
        response.Headers.CacheControl = CacheControl;
        response.Headers[ContentTypeOptionsHeader] = NoSniff;

        return TypedResults.File(
            content.Content,
            contentType: content.ContentType,
            fileDownloadName: content.OriginalFileName);
    }
}
