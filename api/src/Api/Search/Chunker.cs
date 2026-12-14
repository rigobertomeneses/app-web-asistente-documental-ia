using System.Text.RegularExpressions;
using Asistente.Api.Documents.Parsers;

namespace Asistente.Api.Search;

/// <summary>A fragment ready to store: its place in the document, its page and heading, and its text.</summary>
public sealed record ChunkDraft(int Ordinal, int? Page, string? Heading, string Text);

/// <summary>
/// Splits parsed sections into fragments of about <see cref="MinWords"/>–<see cref="MaxWords"/> words.
/// A fragment never crosses a section (a heading or a page). Inside a section, whole paragraphs are packed up to
/// <see cref="MaxWords"/>; a longer paragraph is cut at sentence ends, and a longer sentence at word boundaries.
/// A short section gives a short fragment: merging it with the next one would cross a heading.
/// </summary>
public static partial class Chunker
{
    public const int MinWords = 200;
    public const int MaxWords = 350;

    [GeneratedRegex(@"\n[ \t]*\n\s*")]
    private static partial Regex ParagraphBreak();

    [GeneratedRegex(@"(?<=[.!?;:])\s+")]
    private static partial Regex SentenceBreak();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    public static IReadOnlyList<ChunkDraft> Split(IEnumerable<ParsedSection> sections, int maxWords = MaxWords)
    {
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxWords, 1);

        var drafts = new List<ChunkDraft>();
        foreach (var section in sections)
        {
            foreach (var text in Pack(Pieces(section.Text, maxWords), maxWords))
            {
                drafts.Add(new ChunkDraft(drafts.Count, section.Page, section.Heading, text));
            }
        }
        return drafts;
    }

    public static int CountWords(string text) =>
        string.IsNullOrWhiteSpace(text) ? 0 : Whitespace().Split(text.Trim()).Length;

    /// <summary>Paragraphs of at most <paramref name="maxWords"/> words each, in order.</summary>
    private static IEnumerable<string> Pieces(string text, int maxWords)
    {
        foreach (var raw in ParagraphBreak().Split(text))
        {
            var paragraph = raw.Trim();
            if (paragraph.Length == 0)
            {
                continue;
            }
            if (CountWords(paragraph) <= maxWords)
            {
                yield return paragraph;
                continue;
            }
            foreach (var piece in Pack(SplitLong(paragraph, maxWords), maxWords, " "))
            {
                yield return piece;
            }
        }
    }

    /// <summary>Sentences of a long paragraph; a sentence over the limit is cut into word windows.</summary>
    private static IEnumerable<string> SplitLong(string paragraph, int maxWords)
    {
        foreach (var sentence in SentenceBreak().Split(paragraph))
        {
            var words = Whitespace().Split(sentence.Trim());
            if (words.Length <= maxWords)
            {
                yield return sentence.Trim();
                continue;
            }
            for (var i = 0; i < words.Length; i += maxWords)
            {
                yield return string.Join(' ', words.Skip(i).Take(maxWords));
            }
        }
    }

    /// <summary>Greedy packing: adds pieces while the total stays within <paramref name="maxWords"/>.</summary>
    private static IEnumerable<string> Pack(IEnumerable<string> pieces, int maxWords, string separator = "\n\n")
    {
        var buffer = new List<string>();
        var count = 0;
        foreach (var piece in pieces)
        {
            var words = CountWords(piece);
            if (words == 0)
            {
                continue;
            }
            if (count > 0 && count + words > maxWords)
            {
                yield return string.Join(separator, buffer);
                buffer.Clear();
                count = 0;
            }
            buffer.Add(piece);
            count += words;
        }
        if (count > 0)
        {
            yield return string.Join(separator, buffer);
        }
    }
}
