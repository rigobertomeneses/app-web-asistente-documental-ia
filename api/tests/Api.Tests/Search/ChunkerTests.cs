using Asistente.Api.Documents.Parsers;
using Asistente.Api.Search;

namespace Asistente.Api.Tests.Search;

public class ChunkerTests
{
    private static string Words(int count, string word = "palabra") => string.Join(' ', Enumerable.Repeat(word, count));

    [Fact]
    public void Never_crosses_a_heading_and_keeps_heading_and_page()
    {
        ParsedSection[] sections =
        [
            new(null, "1. Alcance", Words(50, "alcance")),
            new(null, "2. Consulta", Words(60, "consulta")),
        ];

        var chunks = Chunker.Split(sections);

        Assert.Equal(2, chunks.Count);
        Assert.Equal("1. Alcance", chunks[0].Heading);
        Assert.Equal("2. Consulta", chunks[1].Heading);
        Assert.DoesNotContain("consulta", chunks[0].Text, StringComparison.Ordinal);
        Assert.All(chunks, c => Assert.Null(c.Page));
        Assert.Equal([0, 1], chunks.Select(c => c.Ordinal));
    }

    [Fact]
    public void Packs_paragraphs_up_to_the_maximum()
    {
        var text = string.Join("\n\n", Enumerable.Range(0, 6).Select(_ => Words(100)));

        var chunks = Chunker.Split([new ParsedSection(3, null, text)]);

        Assert.Equal(2, chunks.Count);
        Assert.All(chunks, c => Assert.InRange(Chunker.CountWords(c.Text), Chunker.MinWords, Chunker.MaxWords));
        Assert.All(chunks, c => Assert.Equal(3, c.Page));
    }

    [Fact]
    public void Cuts_a_long_paragraph_at_sentences_and_a_long_sentence_at_words()
    {
        var sentences = string.Join(' ', Enumerable.Range(0, 10).Select(_ => Words(79) + " fin."));
        var giant = Words(1000);

        var chunks = Chunker.Split([new ParsedSection(null, "A", sentences), new ParsedSection(null, "B", giant)]);

        Assert.All(chunks, c => Assert.True(Chunker.CountWords(c.Text) <= Chunker.MaxWords));
        Assert.Equal(800, chunks.Where(c => c.Heading == "A").Sum(c => Chunker.CountWords(c.Text)));
        Assert.Equal(1000, chunks.Where(c => c.Heading == "B").Sum(c => Chunker.CountWords(c.Text)));
    }

    [Fact]
    public void Empty_sections_give_no_chunks()
    {
        Assert.Empty(Chunker.Split([new ParsedSection(1, null, "  \n\n  ")]));
    }
}
