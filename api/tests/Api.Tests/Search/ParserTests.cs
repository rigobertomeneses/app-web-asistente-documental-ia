using System.Text;
using Asistente.Api.Documents.Parsers;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace Asistente.Api.Tests.Search;

public class ParserTests
{
    private static byte[] Pdf(params string[] pages)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        foreach (var text in pages)
        {
            var page = builder.AddPage(PageSize.A4);
            page.AddText(text, 12, new PdfPoint(50, 700), font);
        }
        return builder.Build();
    }

    [Fact]
    public void Markdown_headings_open_sections_and_the_first_h1_is_the_title()
    {
        const string md = "# Política de honorarios\n\nIntro.\n\n## 1. Alcance\n\nTexto del alcance.\n\n```\n# no es encabezado\n```\n\n## 2. Mora\n\nRecargo del 3 %.\n";

        var parsed = MarkdownParser.Parse(md);

        Assert.Equal("Política de honorarios", parsed.Title);
        Assert.Null(parsed.PageCount);
        Assert.Equal(["Política de honorarios", "1. Alcance", "2. Mora"], parsed.Sections.Select(s => s.Heading));
        Assert.Contains("# no es encabezado", parsed.Sections[1].Text, StringComparison.Ordinal);
        Assert.All(parsed.Sections, s => Assert.Null(s.Page));
    }

    [Fact]
    public void Plain_text_without_headings_is_one_section_without_heading()
    {
        var parsed = DocumentParser.Parse(DocumentKind.PlainText, Encoding.UTF8.GetBytes("Línea uno.\r\nLínea dos.\r\n"));

        var section = Assert.Single(parsed.Sections);
        Assert.Null(section.Heading);
        Assert.Equal("Línea uno.\nLínea dos.", section.Text);
    }

    [Fact]
    public void Text_that_is_not_utf8_is_read_as_latin1()
    {
        var latin1 = Encoding.Latin1.GetBytes("Vacación");

        Assert.Equal("Vacación", TextDecoder.Decode(latin1));
        Assert.Equal("Vacación", TextDecoder.Decode([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("Vacación")]));
    }

    [Fact]
    public void Pdf_gives_one_section_per_page_with_its_number()
    {
        var parsed = DocumentParser.Parse(DocumentKind.Pdf, Pdf("Primera pagina del manual", "Segunda pagina del manual"));

        Assert.Equal(2, parsed.PageCount);
        Assert.Equal([1, 2], parsed.Sections.Select(s => s.Page));
        Assert.Contains("Segunda", parsed.Sections[1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Broken_pdf_is_a_parse_failure_with_a_reason()
    {
        var ex = Assert.Throws<DocumentParseException>(() => DocumentParser.Parse(DocumentKind.Pdf, Encoding.ASCII.GetBytes("%PDF-1.7 roto")));

        Assert.False(string.IsNullOrWhiteSpace(ex.Message));
    }

    [Theory]
    [InlineData("manual.pdf", "application/pdf", DocumentKind.Pdf)]
    [InlineData("manual.PDF", "", DocumentKind.Pdf)]
    public void Detects_pdf_by_extension_media_type_and_header(string name, string mediaType, DocumentKind kind)
    {
        Assert.Equal(kind, DocumentTypes.Detect(name, mediaType, Pdf("hola"))?.Kind);
    }

    [Theory]
    [InlineData("guia.md", "text/markdown", DocumentKind.Markdown)]
    [InlineData("guia.md", "application/octet-stream", DocumentKind.Markdown)]
    [InlineData("notas.txt", "text/plain; charset=utf-8", DocumentKind.PlainText)]
    public void Detects_text_kinds(string name, string mediaType, DocumentKind kind)
    {
        Assert.Equal(kind, DocumentTypes.Detect(name, mediaType, Encoding.UTF8.GetBytes("# Hola\n\ntexto"))?.Kind);
    }

    [Theory]
    [InlineData("foto.png", "image/png")]
    [InlineData("planilla.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [InlineData("manual.pdf", "text/plain")]
    [InlineData("sin-extension", "text/plain")]
    public void Rejects_other_types(string name, string mediaType)
    {
        Assert.Null(DocumentTypes.Detect(name, mediaType, Encoding.UTF8.GetBytes("texto")));
    }

    [Fact]
    public void Rejects_a_pdf_extension_without_a_pdf_header_and_binary_text()
    {
        Assert.Null(DocumentTypes.Detect("manual.pdf", "application/pdf", Encoding.UTF8.GetBytes("no soy un pdf")));
        Assert.Null(DocumentTypes.Detect("notas.txt", "text/plain", [0x41, 0x00, 0x42]));
    }
}
