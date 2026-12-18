using System.Text;

namespace Talim.Erp.Srm.Application.Common;

/// <summary>
/// Determines an uploaded document's content type from its leading bytes.
///
/// The multipart <c>Content-Type</c> header is attacker-controlled: a client can label a Windows executable
/// "application/pdf" and, if the header were trusted, it would be stored under that type and later handed back
/// under it. So the type that gets persisted and served is the one read out of the bytes.
///
/// Written fresh for this module rather than shared with anything else, and deliberately so: sniffing decides
/// <em>acceptance</em>, and acceptance is per-consumer policy. An avatar feature accepting only images has
/// nothing to say about which document formats a partner file may use.
///
/// <para>
/// Two formats cannot be settled by signature alone, and both are handled by narrowing rather than by trusting:
/// </para>
/// <list type="bullet">
///   <item>
///     DOCX and XLSX are ZIP archives. The ZIP signature cannot tell one from the other, nor either from an
///     arbitrary archive, so the extension disambiguates <em>within a closed set</em> — and anything that is a
///     ZIP without one of those two extensions is refused outright. The extension never opens a door by itself;
///     it only chooses between two already behind one.
///   </item>
///   <item>
///     CSV has no magic number — no byte prefix distinguishes it from any other text. It is therefore accepted
///     on the extension PLUS a check that the leading bytes are valid UTF-8 free of control characters. That is
///     the honest limit of sniffing a text format, and it is why documents are served with
///     <c>Content-Disposition: attachment</c> rather than rendered inline.
///   </item>
/// </list>
/// </summary>
public static class DocumentFileTypeSniffer
{
    private const int HeaderBytes = 8;
    private const int TextProbeBytes = 8192;

    private const string Xlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string Docx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private static readonly byte[] Pdf = { 0x25, 0x50, 0x44, 0x46 };                    // %PDF
    private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
    private static readonly byte[] Jpeg = { 0xFF, 0xD8, 0xFF };
    private static readonly byte[] Zip = { 0x50, 0x4B, 0x03, 0x04 };                    // PK.. — OOXML container

    /// <summary>
    /// Returns true and the canonical content type when the file is one this module accepts. Always leaves
    /// <paramref name="stream"/> rewound to position 0, whatever the outcome — the caller uploads from it next,
    /// and a stream left where sniffing stopped would store a truncated file.
    /// </summary>
    public static bool TrySniff(Stream stream, string fileName, out string contentType)
    {
        contentType = string.Empty;

        if (stream is null || !stream.CanRead || !stream.CanSeek || stream.Length == 0)
        {
            return false;
        }

        try
        {
            var header = new byte[HeaderBytes];
            stream.Position = 0;
            var read = stream.Read(header, 0, HeaderBytes);
            if (read == 0)
            {
                return false;
            }

            var head = header.AsSpan(0, read);

            if (StartsWith(head, Pdf)) { contentType = "application/pdf"; return true; }
            if (StartsWith(head, Png)) { contentType = "image/png"; return true; }
            if (StartsWith(head, Jpeg)) { contentType = "image/jpeg"; return true; }

            // An OOXML file is a zip. The zip header alone cannot tell .xlsx from .docx from an arbitrary
            // archive, so the extension disambiguates — and anything that is a zip WITHOUT one of those two
            // extensions is refused outright.
            if (StartsWith(head, Zip))
            {
                if (HasExtension(fileName, ".xlsx")) { contentType = Xlsx; return true; }
                if (HasExtension(fileName, ".docx")) { contentType = Docx; return true; }
                return false;
            }

            if (HasExtension(fileName, ".csv") && LooksLikeText(stream))
            {
                contentType = "text/csv";
                return true;
            }

            return false;
        }
        finally
        {
            stream.Position = 0;
        }
    }

    private static bool StartsWith(ReadOnlySpan<byte> head, ReadOnlySpan<byte> magic) =>
        head.Length >= magic.Length && head[..magic.Length].SequenceEqual(magic);

    private static bool HasExtension(string fileName, string extension) =>
        fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase);

    private static bool LooksLikeText(Stream stream)
    {
        stream.Position = 0;
        var probeLength = (int)Math.Min(TextProbeBytes, stream.Length);
        var probe = new byte[probeLength];
        var read = stream.Read(probe, 0, probeLength);

        foreach (var b in probe.AsSpan(0, read))
        {
            // Reject NULs and C0 control bytes other than tab, LF, CR.
            if (b == 0x00 || (b < 0x20 && b != 0x09 && b != 0x0A && b != 0x0D))
            {
                return false;
            }
        }

        try
        {
            _ = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(probe, 0, read);
        }
        catch (DecoderFallbackException)
        {
            // A multi-byte sequence truncated at the probe boundary would false-negative here; that is
            // acceptable and errs toward rejection, which is the safe direction for an acceptance check.
            return false;
        }

        return true;
    }
}
