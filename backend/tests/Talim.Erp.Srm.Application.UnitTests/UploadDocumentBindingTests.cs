using System.Net.Http.Headers;
using FastEndpoints;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Talim.Erp.Srm.Api.Endpoints.Documents;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Pins how an upload's tags arrive off the wire. <c>TagIds</c> is the repo's only list bound from a FORM rather
/// than a query string, and the client sends it as one repeated <c>tagIds</c> field per tag. Building the
/// <see cref="UploadDocumentRequest"/> by hand (as <c>DocumentTagsEndpointTests</c> does) skips the binder
/// entirely, so it would stay green if repeated fields collapsed to the last one or to none.
/// <para>
/// Drives FastEndpoints' real <see cref="RequestBinder{TRequest}"/> over a real multipart body, parsed by
/// ASP.NET Core's own form reader. No server, no HTTP.
/// </para>
/// </summary>
public class UploadDocumentBindingTests
{
    private static readonly Guid A = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid B = Guid.Parse("22222222-2222-2222-2222-222222222222");

    /// <summary>Binds a multipart body carrying a file, a title and the given repeated <c>tagIds</c> fields.</summary>
    private static async Task<UploadDocumentRequest> BindAsync(params Guid[] tagIds)
    {
        using var content = new MultipartFormDataContent();
        var file = new ByteArrayContent([0x25, 0x50, 0x44, 0x46]);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        content.Add(file, "file", "mou.pdf");
        content.Add(new StringContent("Signed MoU"), "title");
        foreach (var id in tagIds)
            content.Add(new StringContent(id.ToString()), "tagIds");

        var ctx = new DefaultHttpContext();
        ctx.Request.Method = HttpMethods.Post;
        ctx.Request.ContentType = content.Headers.ContentType!.ToString();
        ctx.Request.Body = new MemoryStream(await content.ReadAsByteArrayAsync());

        var failures = new List<ValidationFailure>();
        var req = await new RequestBinder<UploadDocumentRequest>().BindAsync(
            new BinderContext(ctx, failures, null, false, Array.Empty<string>()), CancellationToken.None);

        Assert.Empty(failures);
        return req;
    }

    [Fact]
    public async Task Repeated_tagIds_fields_bind_as_separate_ids()
    {
        var req = await BindAsync(A, B);

        Assert.Equal(new[] { A, B }, req.TagIds);
    }

    [Fact]
    public async Task A_single_tagIds_field_binds_as_one_id()
    {
        var req = await BindAsync(A);

        Assert.Equal(new[] { A }, req.TagIds);
    }

    [Fact]
    public async Task No_tagIds_field_binds_no_tags()
    {
        var req = await BindAsync();

        Assert.True(req.TagIds is null or { Count: 0 });
        // The rest of the form still binds, so a missing tag field is not mistaken for a broken body.
        Assert.Equal("Signed MoU", req.Title);
        Assert.NotNull(req.File);
    }
}
