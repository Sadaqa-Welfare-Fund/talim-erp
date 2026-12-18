using System.Text;
using Talim.Erp.Srm.Application.Common;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The sniffer is the whole acceptance policy, and the header a client sends is never part of it. These assert
/// both halves: what gets in, and — more importantly — what the two format families that cannot be settled by
/// signature alone are prevented from smuggling.
/// </summary>
public class DocumentFileTypeSnifferTests
{
    private static MemoryStream Bytes(params byte[] content) => new(content);

    private static MemoryStream Text(string content) => new(Encoding.UTF8.GetBytes(content));

    private static readonly byte[] PdfHeader = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34];
    private static readonly byte[] PngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] JpegHeader = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46];
    private static readonly byte[] ZipHeader = [0x50, 0x4B, 0x03, 0x04, 0x14, 0x00, 0x06, 0x00];

    // ── What is accepted ──────────────────────────────────────────────────────

    [Fact]
    public void A_pdf_is_recognised()
    {
        Assert.True(DocumentFileTypeSniffer.TrySniff(Bytes(PdfHeader), "mou.pdf", out var contentType));
        Assert.Equal("application/pdf", contentType);
    }

    [Fact]
    public void A_png_is_recognised()
    {
        Assert.True(DocumentFileTypeSniffer.TrySniff(Bytes(PngHeader), "scan.png", out var contentType));
        Assert.Equal("image/png", contentType);
    }

    [Fact]
    public void A_jpeg_is_recognised()
    {
        Assert.True(DocumentFileTypeSniffer.TrySniff(Bytes(JpegHeader), "scan.jpg", out var contentType));
        Assert.Equal("image/jpeg", contentType);
    }

    [Theory]
    [InlineData("agreement.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [InlineData("budget.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    public void An_office_archive_is_recognised_by_signature_plus_extension(string fileName, string expected)
    {
        Assert.True(DocumentFileTypeSniffer.TrySniff(Bytes(ZipHeader), fileName, out var contentType));
        Assert.Equal(expected, contentType);
    }

    [Fact]
    public void A_csv_is_recognised_by_extension_plus_a_text_probe()
    {
        Assert.True(DocumentFileTypeSniffer.TrySniff(Text("name,amount\nAcme,100\n"), "ledger.csv", out var contentType));
        Assert.Equal("text/csv", contentType);
    }

    /// <summary>Tab, LF and CR are legal in text; only they, among the control bytes.</summary>
    [Fact]
    public void A_csv_containing_tabs_and_newlines_is_still_text()
    {
        Assert.True(DocumentFileTypeSniffer.TrySniff(Text("a\tb\r\nc\td\r\n"), "ledger.csv", out _));
    }

    // ── The header the client sent is irrelevant ──────────────────────────────

    /// <summary>
    /// The point of the whole class. Nothing here takes the client's declared type as an argument, so a
    /// mislabelled file is stored as what it is — asserted by naming a PDF `.png` and getting `application/pdf`.
    /// </summary>
    [Fact]
    public void A_mislabelled_file_is_typed_by_its_bytes()
    {
        Assert.True(DocumentFileTypeSniffer.TrySniff(Bytes(PdfHeader), "definitely-an-image.png", out var contentType));
        Assert.Equal("application/pdf", contentType);
    }

    // ── What is refused ───────────────────────────────────────────────────────

    /// <summary>
    /// The narrowing that makes accepting OOXML safe: a ZIP is only ever admitted as one of two known office
    /// formats. Any other archive — including one renamed to look harmless — is refused rather than stored under
    /// a guessed type.
    /// </summary>
    [Theory]
    [InlineData("archive.zip")]
    [InlineData("payload.jar")]
    [InlineData("no-extension")]
    [InlineData("sneaky.pdf")]
    public void An_archive_without_a_recognised_office_extension_is_refused(string fileName)
    {
        Assert.False(DocumentFileTypeSniffer.TrySniff(Bytes(ZipHeader), fileName, out var contentType));
        Assert.Equal(string.Empty, contentType);
    }

    /// <summary>The `.csv` extension alone proves nothing, which is exactly why the probe exists — a binary
    /// renamed `.csv` must not be admitted as text.</summary>
    [Fact]
    public void A_binary_renamed_csv_is_refused()
    {
        Assert.False(DocumentFileTypeSniffer.TrySniff(Bytes(0x00, 0x01, 0x02, 0x03), "ledger.csv", out _));
    }

    /// <summary>
    /// Tab, LF and CR are the only control bytes text may carry. Everything else in the C0 range is refused —
    /// asserted per byte rather than with one example, because the guard is a range check and an off-by-one at
    /// either end would still pass a single case. The bytes are written numerically on purpose: a control
    /// character embedded in a source literal is invisible to whoever reads the test next.
    /// </summary>
    [Theory]
    [InlineData(0x00)] // NUL
    [InlineData(0x07)] // BEL
    [InlineData(0x08)] // BS - one below the allowed tab
    [InlineData(0x0B)] // VT - one above the allowed LF
    [InlineData(0x0E)] // SO - one above the allowed CR
    [InlineData(0x1F)] // US - the top of the C0 range
    public void Text_carrying_a_control_byte_is_refused(byte control)
    {
        var content = "name,amount"u8.ToArray().Append(control).ToArray();

        Assert.False(DocumentFileTypeSniffer.TrySniff(new MemoryStream(content), "ledger.csv", out _));
    }

    /// <summary>The other side of the same range check: the three that are allowed stay allowed.</summary>
    [Theory]
    [InlineData(0x09)] // tab
    [InlineData(0x0A)] // LF
    [InlineData(0x0D)] // CR
    public void Text_carrying_an_allowed_whitespace_byte_is_accepted(byte whitespace)
    {
        var content = "name,amount"u8.ToArray().Append(whitespace).ToArray();

        Assert.True(DocumentFileTypeSniffer.TrySniff(new MemoryStream(content), "ledger.csv", out _));
    }

    [Fact]
    public void Invalid_utf8_is_refused()
    {
        // 0xC3 opens a two-byte sequence that 0x28 does not complete.
        Assert.False(DocumentFileTypeSniffer.TrySniff(Bytes(0x41, 0xC3, 0x28, 0x42), "ledger.csv", out _));
    }

    [Fact]
    public void Plain_text_without_the_csv_extension_is_refused()
    {
        Assert.False(DocumentFileTypeSniffer.TrySniff(Text("just some text"), "notes.txt", out _));
    }

    [Fact]
    public void An_unrecognised_signature_is_refused()
    {
        Assert.False(DocumentFileTypeSniffer.TrySniff(Bytes(0x4D, 0x5A, 0x90, 0x00), "installer.exe", out _));
    }

    [Fact]
    public void An_empty_file_is_refused()
    {
        Assert.False(DocumentFileTypeSniffer.TrySniff(new MemoryStream(), "empty.pdf", out _));
    }

    // ── The stream contract ───────────────────────────────────────────────────

    /// <summary>
    /// The caller uploads from this stream immediately afterwards. Left where sniffing stopped, the stored file
    /// would be truncated by however many bytes were probed — a defect that only shows up in the stored content,
    /// never at the call site.
    /// </summary>
    [Fact]
    public void The_stream_is_rewound_after_a_match()
    {
        var stream = Bytes(PdfHeader);

        DocumentFileTypeSniffer.TrySniff(stream, "mou.pdf", out _);

        Assert.Equal(0, stream.Position);
    }

    [Fact]
    public void The_stream_is_rewound_after_a_refusal()
    {
        var stream = Bytes(0x4D, 0x5A, 0x90, 0x00);

        DocumentFileTypeSniffer.TrySniff(stream, "installer.exe", out _);

        Assert.Equal(0, stream.Position);
    }

    /// <summary>A stream already read past — which is what a caller hands over when something else inspected it
    /// first — is sniffed from the beginning, not from where it was left.</summary>
    [Fact]
    public void A_stream_left_mid_read_is_still_sniffed_from_the_start()
    {
        var stream = Bytes(PdfHeader);
        stream.Position = 4;

        Assert.True(DocumentFileTypeSniffer.TrySniff(stream, "mou.pdf", out var contentType));
        Assert.Equal("application/pdf", contentType);
    }

    /// <summary>A non-seekable stream cannot be sniffed and then uploaded from, so it is refused rather than
    /// half-read. The endpoint copies into a seekable buffer precisely to avoid arriving here.</summary>
    [Fact]
    public void A_non_seekable_stream_is_refused()
    {
        Assert.False(DocumentFileTypeSniffer.TrySniff(new NonSeekableStream(PdfHeader), "mou.pdf", out _));
    }

    private sealed class NonSeekableStream(byte[] content) : MemoryStream(content)
    {
        public override bool CanSeek => false;
    }
}
