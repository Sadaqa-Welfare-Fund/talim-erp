using System.Text;
using Microsoft.AspNetCore.Http;
using Talim.Erp.Srm.Api.Endpoints.Documents;
using Talim.Erp.Srm.Application.Features.Documents.Queries.DownloadDocument;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The download response's security surface. Serving arbitrary uploaded bytes back to a browser is the riskiest
/// thing this feature does, and these four properties are what make it safe — so they are asserted rather than
/// assumed, including the one that comes from the framework rather than from code written here.
/// </summary>
public class DocumentContentResponseTests
{
    private static DocumentContent Content(
        string contentType = "application/pdf",
        string fileName = "mou.pdf") =>
        new(new MemoryStream(Encoding.UTF8.GetBytes("bytes")), contentType, fileName);

    private static (HttpResponse Response, Microsoft.AspNetCore.Http.HttpResults.FileStreamHttpResult Result)
        Write(DocumentContent content)
    {
        var context = new DefaultHttpContext();
        var result = DocumentContentResponseWriter.Write(context.Response, content);
        return (context.Response, result);
    }

    [Fact]
    public void The_response_is_privately_cacheable()
    {
        var (response, _) = Write(Content());

        Assert.Equal("private, max-age=86400", response.Headers.CacheControl);
    }

    [Fact]
    public void The_response_forbids_content_type_sniffing()
    {
        var (response, _) = Write(Content());

        Assert.Equal("nosniff", response.Headers["X-Content-Type-Options"]);
    }

    /// <summary>
    /// The attachment guarantee, which is framework behaviour rather than a header this code writes: supplying a
    /// download name is what makes the result an attachment instead of something a browser may render in this
    /// origin. Asserted so that dropping the argument — or a framework change to what it means — fails here
    /// rather than silently turning every document into a page served from our own origin.
    /// </summary>
    [Fact]
    public void The_response_is_an_attachment_rather_than_something_the_browser_may_render()
    {
        var (_, result) = Write(Content(fileName: "signed-mou.pdf"));

        Assert.Equal("signed-mou.pdf", result.FileDownloadName);
    }

    /// <summary>Forward-only stream from storage; a ranged read needs to seek, so range processing must stay
    /// off. Stated as an assertion so it is a decision rather than an accident of the default.</summary>
    [Fact]
    public void The_response_does_not_offer_range_processing()
    {
        var (_, result) = Write(Content());

        Assert.False(result.EnableRangeProcessing);
    }

    /// <summary>The type served is the one the row recorded — whatever was sniffed at upload, not the name's
    /// extension and not whatever a client once claimed.</summary>
    [Theory]
    [InlineData("application/pdf")]
    [InlineData("text/csv")]
    [InlineData("application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    public void The_response_serves_the_type_the_document_recorded(string contentType)
    {
        var (_, result) = Write(Content(contentType: contentType));

        Assert.Equal(contentType, result.ContentType);
    }

    /// <summary>Every document gets the same treatment. TALIM forces the attachment only for PDFs and office
    /// attachments because it also serves images inline in galleries; there is no inline case here, so an image
    /// is an attachment too.</summary>
    [Fact]
    public void An_image_is_an_attachment_too()
    {
        var (response, result) = Write(Content(contentType: "image/png", fileName: "scan.png"));

        Assert.Equal("scan.png", result.FileDownloadName);
        Assert.Equal("nosniff", response.Headers["X-Content-Type-Options"]);
    }
}
