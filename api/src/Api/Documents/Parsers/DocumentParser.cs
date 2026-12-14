using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Asistente.Api.Documents.Parsers;

/// <summary>A run of text with one page and one heading: the chunker never mixes two sections in one chunk.</summary>
public sealed record ParsedSection(int? Page, string? Heading, string Text);

/// <summary>What a parser extracts. <c>PageCount</c> is null for Markdown and plain text.</summary>
public sealed record ParsedDocument(IReadOnlyList<ParsedSection> Sections, int? PageCount, string? Title);

/// <summary>The file could not be read; <see cref="Exception.Message"/> is the reason stored on the document.</summary>
public sealed class DocumentParseException : Exception
{
    public DocumentParseException()
    {
    }

    public DocumentParseException(string message) : base(message)
    {
    }

    public DocumentParseException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

public static class DocumentParser
{
    public static ParsedDocument Parse(DocumentKind kind, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return kind switch
        {
            DocumentKind.Pdf => PdfTextParser.Parse(content),
            DocumentKind.Markdown or DocumentKind.PlainText => MarkdownParser.Parse(TextDecoder.Decode(content)),
            _ => throw new DocumentParseException("Tipo de archivo no admitido."),
        };
    }
}

/// <summary>Text per page with PdfPig, in content order. Pages have no headings (PDF has no reliable markup for them).</summary>
public static class PdfTextParser
{
    public static ParsedDocument Parse(byte[] content)
    {
        try
        {
            using var pdf = PdfDocument.Open(content);
            if (pdf.NumberOfPages == 0)
            {
                throw new DocumentParseException("El PDF no tiene páginas.");
            }
            var sections = new List<ParsedSection>(pdf.NumberOfPages);
            foreach (var page in pdf.GetPages())
            {
                var text = ContentOrderTextExtractor.GetText(page, true);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    sections.Add(new ParsedSection(page.Number, null, text.Replace("\r\n", "\n", StringComparison.Ordinal)));
                }
            }
            return new ParsedDocument(sections, pdf.NumberOfPages, null);
        }
        catch (Exception ex) when (ex is not DocumentParseException and not OutOfMemoryException)
        {
            throw new DocumentParseException("No se pudo leer el PDF: está dañado o protegido con contraseña.", ex);
        }
    }
}

/// <summary>
/// Markdown and plain text. Lines starting with one to six <c>#</c> open a new section (outside fenced code); the text
/// before the first heading has no heading. The first level-1 heading is the suggested title.
/// </summary>
public static partial class MarkdownParser
{
    [GeneratedRegex(@"^ {0,3}(#{1,6})[ \t]+(.+?)[ \t]*#*[ \t]*$")]
    private static partial Regex HeadingLine();

    public static ParsedDocument Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var sections = new List<ParsedSection>();
        string? heading = null;
        string? title = null;
        var body = new StringBuilder();
        var inFence = false;

        foreach (var line in text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            var trimmed = line.TrimStart();
            if (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
            {
                inFence = !inFence;
            }

            var match = inFence ? Match.Empty : HeadingLine().Match(line);
            if (match.Success)
            {
                Flush(sections, heading, body);
                heading = match.Groups[2].Value.Trim();
                if (title is null && match.Groups[1].Value.Length == 1)
                {
                    title = heading;
                }
                continue;
            }
            body.Append(line).Append('\n');
        }
        Flush(sections, heading, body);
        return new ParsedDocument(sections, null, title);
    }

    /// <summary>The first level-1 heading, used as the title when the upload does not bring one.</summary>
    public static string? FindTitle(string text) => Parse(text).Title;

    private static void Flush(List<ParsedSection> sections, string? heading, StringBuilder body)
    {
        var text = body.ToString().Trim();
        body.Clear();
        if (text.Length > 0)
        {
            sections.Add(new ParsedSection(null, heading, text));
        }
    }
}

/// <summary>UTF-8 (with or without BOM); a file that is not valid UTF-8 is read as Latin-1, which never fails.</summary>
public static class TextDecoder
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static string Decode(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var span = content.AsSpan();
        if (span.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
        {
            span = span[3..];
        }
        try
        {
            return StrictUtf8.GetString(span);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(span);
        }
    }
}
