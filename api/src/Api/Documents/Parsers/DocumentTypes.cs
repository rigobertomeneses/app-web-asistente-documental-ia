namespace Asistente.Api.Documents.Parsers;

public enum DocumentKind
{
    Pdf,
    Markdown,
    PlainText,
}

/// <summary>The type the API accepted for a file and the media type it stores for it.</summary>
public sealed record DetectedType(DocumentKind Kind, string MediaType);

/// <summary>
/// Decides the real type of an upload from its extension, the media type the client sent and the first bytes. The
/// extension picks the kind; the media type must agree with it (or be generic); the content must look like that kind.
/// Anything else is unsupported (415 <c>unsupported_file_type</c>).
/// </summary>
public static class DocumentTypes
{
    public const string PdfMediaType = "application/pdf";
    public const string MarkdownMediaType = "text/markdown";
    public const string PlainTextMediaType = "text/plain";

    private static readonly string[] Generic = ["", "application/octet-stream"];
    private static readonly string[] PdfTypes = [PdfMediaType, "application/x-pdf", .. Generic];
    private static readonly string[] MarkdownTypes = [MarkdownMediaType, "text/x-markdown", PlainTextMediaType, .. Generic];
    private static readonly string[] PlainTextTypes = [PlainTextMediaType, .. Generic];

    public static DetectedType? Detect(string? fileName, string? mediaType, ReadOnlySpan<byte> content)
    {
        var extension = Path.GetExtension(fileName ?? "").ToUpperInvariant();
        var declared = (mediaType ?? "").Split(';')[0].Trim().ToUpperInvariant();

        DetectedType? candidate = extension switch
        {
            ".PDF" when Allows(PdfTypes, declared) && LooksLikePdf(content) => new(DocumentKind.Pdf, PdfMediaType),
            ".MD" or ".MARKDOWN" when Allows(MarkdownTypes, declared) && LooksLikeText(content) => new(DocumentKind.Markdown, MarkdownMediaType),
            ".TXT" when Allows(PlainTextTypes, declared) && LooksLikeText(content) => new(DocumentKind.PlainText, PlainTextMediaType),
            _ => null,
        };
        return candidate;
    }

    private static bool Allows(string[] accepted, string declared) =>
        accepted.Any(a => string.Equals(a, declared, StringComparison.OrdinalIgnoreCase));

    /// <summary>A PDF starts with <c>%PDF-</c>; the specification allows it anywhere in the first 1024 bytes.</summary>
    internal static bool LooksLikePdf(ReadOnlySpan<byte> content)
    {
        var head = content[..Math.Min(content.Length, 1024)];
        return head.IndexOf("%PDF-"u8) >= 0;
    }

    /// <summary>Text has no NUL bytes; binary files (PDF, images, Office) almost always do in their first bytes.</summary>
    internal static bool LooksLikeText(ReadOnlySpan<byte> content)
    {
        var head = content[..Math.Min(content.Length, 8192)];
        return head.IndexOf((byte)0) < 0;
    }
}
