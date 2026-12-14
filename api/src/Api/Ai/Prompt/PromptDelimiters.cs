using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Asistente.Api.Ai.Prompt;

/// <summary>
/// The tags that delimit sources and the question in the text form of the prompt, and how text that imitates them is
/// neutralized: the opening "&lt;" of a look-alike tag becomes the fullwidth "＜" (U+FF1C). It is a one-for-one swap,
/// so the neutralized text has the same length and character offsets as the chunk, and citations still line up.
/// </summary>
public static partial class PromptDelimiters
{
    public const string DocumentsTag = "documents";
    public const string DocumentTag = "document";
    public const string QuestionTag = "question";

    /// <summary>The character that replaces the "&lt;" of a neutralized tag.</summary>
    public const char NeutralizedOpen = '＜';

    /// <summary>Replaces the "&lt;" of anything that looks like one of our tags (open or close, any case or spacing).</summary>
    public static string Neutralize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return LookAlikeTag().Replace(text, m => NeutralizedOpen + m.Value[1..]);
    }

    /// <summary>A title goes inside an attribute: one line, no double quotes, no look-alike tags.</summary>
    public static string NeutralizeTitle(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        var oneLine = title.Replace('\r', ' ').Replace('\n', ' ').Replace('"', '\'');
        return Neutralize(oneLine);
    }

    /// <summary>True when the text contains a sequence that imitates one of our tags.</summary>
    public static bool HasLookAlikeTag(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return LookAlikeTag().IsMatch(text);
    }

    // "<" plus optional spaces and "/" plus a tag name we use (or one an attacker would guess: system, instructions).
    [GeneratedRegex(@"<\s*/?\s*(documents?|question|system|instructions?|sources?)(?=[\s>/=]|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    internal static partial Regex LookAlikeTag();
}

/// <summary>
/// Text form of <see cref="PromptParts"/>: the system text, then every source inside its own document tag with index,
/// title and chunk id, then the question in its tag. Providers without document blocks send this; it is also what
/// tests and diagnostics read. The Claude provider sends the same parts as document blocks instead.
/// </summary>
public static class PromptText
{
    public static string RenderSources(IReadOnlyList<PromptDocument> documents)
    {
        ArgumentNullException.ThrowIfNull(documents);
        var text = new StringBuilder();
        text.Append('<').Append(PromptDelimiters.DocumentsTag).Append(">\n");
        for (var i = 0; i < documents.Count; i++)
        {
            var document = documents[i];
            text.Append(CultureInfo.InvariantCulture, $"<{PromptDelimiters.DocumentTag} index=\"{i + 1}\" chunk=\"{document.ChunkId}\" title=\"{document.Title}\">\n");
            text.Append(document.Text);
            text.Append("\n</").Append(PromptDelimiters.DocumentTag).Append(">\n");
        }
        text.Append("</").Append(PromptDelimiters.DocumentsTag).Append('>');
        return text.ToString();
    }

    public static string Render(PromptParts parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        return string.Concat(
            parts.System.TrimEnd(), "\n\n",
            RenderSources(parts.Documents), "\n\n",
            "<", PromptDelimiters.QuestionTag, ">\n", parts.Question, "\n</", PromptDelimiters.QuestionTag, ">");
    }
}
