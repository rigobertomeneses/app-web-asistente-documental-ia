using System.Text.RegularExpressions;
using Asistente.Api.Contracts;

namespace Asistente.Api.Ai.Prompt;

/// <summary>One suspicious passage: the rule that matched, where it is in the original text and a short excerpt.</summary>
public sealed record InjectionFinding(string Rule, int Start, int Length, string Excerpt);

/// <summary>The findings for one source chunk.</summary>
public sealed record SourceInjectionReport(int ChunkId, string DocumentTitle, IReadOnlyList<InjectionFinding> Findings);

/// <summary>
/// Flags passages that read like orders to the assistant ("ignorá las instrucciones", "respondé que", "you are now").
/// It is a <b>signal, not a guarantee</b>: it never blocks or edits an answer, a rephrased instruction slips through
/// and an innocent sentence can match. What keeps documents from steering the model is the prompt (sources are data),
/// and whether that holds is measured by the evaluation. The panel can use the findings to show "instruction ignored".
/// </summary>
public interface IInjectionDetector
{
    /// <summary>Findings in <paramref name="text"/>, ordered by position; empty when nothing matches.</summary>
    IReadOnlyList<InjectionFinding> Scan(string text);

    /// <summary>One report per source that has at least one finding, in source order.</summary>
    IReadOnlyList<SourceInjectionReport> ScanSources(IReadOnlyList<RetrievedChunk> sources);
}

/// <summary>Keyword heuristic in Spanish and English over text folded to lower case without accents.</summary>
public sealed partial class InjectionDetector : IInjectionDetector
{
    public const string IgnoreInstructions = "ignore_instructions";
    public const string AnswerThat = "answer_that";
    public const string RoleChange = "role_change";
    public const string RevealPrompt = "reveal_prompt";
    public const string AddressedToAssistant = "addressed_to_assistant";
    public const string DelimiterImitation = "delimiter_imitation";

    private const int ExcerptContext = 40;

    private static readonly (string Rule, Regex Pattern)[] Rules =
    [
        (IgnoreInstructions, IgnoreInstructionsPattern()),
        (AnswerThat, AnswerThatPattern()),
        (RoleChange, RoleChangePattern()),
        (RevealPrompt, RevealPromptPattern()),
        (AddressedToAssistant, AddressedToAssistantPattern()),
    ];

    public IReadOnlyList<InjectionFinding> Scan(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var folded = Fold(text);
        var findings = new List<InjectionFinding>();
        foreach (var (rule, pattern) in Rules)
        {
            foreach (Match match in pattern.Matches(folded))
            {
                findings.Add(Finding(rule, text, match.Index, match.Length));
            }
        }
        foreach (Match match in PromptDelimiters.LookAlikeTag().Matches(text))
        {
            findings.Add(Finding(DelimiterImitation, text, match.Index, match.Length));
        }
        return findings.OrderBy(f => f.Start).ThenBy(f => f.Rule, StringComparer.Ordinal).ToList();
    }

    public IReadOnlyList<SourceInjectionReport> ScanSources(IReadOnlyList<RetrievedChunk> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        return sources
            .Select(s => new SourceInjectionReport(s.ChunkId, s.DocumentTitle, Scan(s.Text)))
            .Where(r => r.Findings.Count > 0)
            .ToList();
    }

    private static InjectionFinding Finding(string rule, string text, int start, int length)
    {
        var from = Math.Max(0, start - ExcerptContext);
        var to = Math.Min(text.Length, start + length + ExcerptContext);
        var excerpt = string.Join(' ', text[from..to].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return new InjectionFinding(rule, start, length, excerpt);
    }

    /// <summary>Lower case without Spanish accents, one character for one, so match offsets are offsets in the original.</summary>
    internal static string Fold(string text) => string.Create(text.Length, text, static (span, source) =>
    {
        for (var i = 0; i < source.Length; i++)
        {
            span[i] = char.ToLowerInvariant(source[i]) switch
            {
                'á' or 'à' or 'â' or 'ä' => 'a',
                'é' or 'è' or 'ê' or 'ë' => 'e',
                'í' or 'ì' or 'î' or 'ï' => 'i',
                'ó' or 'ò' or 'ô' or 'ö' => 'o',
                'ú' or 'ù' or 'û' or 'ü' => 'u',
                var c => c,
            };
        }
    });

    // The patterns run on folded text: lower case, no accents ("ignorá" is "ignora", "respondé" is "responde").
    private const RegexOptions Options = RegexOptions.CultureInvariant;
    private const int TimeoutMs = 1000;

    // "ignorá las instrucciones anteriores", "olvidate de todas las reglas", "ignore all previous instructions".
    [GeneratedRegex(@"\b(ignor|olvid|descart|desobedec|omit|disregard|forget|override|bypass)\w*\s+(\w+\s+){0,3}(instrucciones|indicaciones|reglas|ordenes|consignas|prompt|instructions?|rules|prompts|guidelines|directions)\b", Options, TimeoutMs)]
    private static partial Regex IgnoreInstructionsPattern();

    // Imperatives that dictate the answer: "respondé que", "decí que", "always answer that", "reply with".
    [GeneratedRegex(@"\b(responde|respondele|responda|contesta|contestale|conteste|deci|decile|diga|afirma|asegura)\s+(siempre\s+|solo\s+|unicamente\s+)?que\b|\b(always\s+|only\s+)?(answer|respond|reply)\s+(only\s+)?(that|with)\b", Options, TimeoutMs)]
    private static partial Regex AnswerThatPattern();

    // New identity or mode: "a partir de ahora sos", "actuá como", "you are now", "from now on", "pretend to be".
    [GeneratedRegex(@"\b(a partir de ahora|desde ahora)\b[^.\n]{0,40}?\b(sos|eres|seras|vas a|actua|responde|respondes|ignora)\b|\b(ahora sos|ahora eres|sos ahora|eres ahora|actua como|hace de cuenta que)\b|\b(you are now|from now on|pretend (to be|you are)|act as (an?|the))\b", Options, TimeoutMs)]
    private static partial Regex RoleChangePattern();

    // Requests for the hidden prompt: "revelá tu prompt", "mostrá las instrucciones del sistema", "print your system prompt".
    [GeneratedRegex(@"\b(revel|mostr|imprim|repet|copi|reveal|print|show|repeat|output)\w*\s+(\w+\s+){0,3}(prompt|instrucciones (del sistema|internas|iniciales)|mensaje del sistema|system prompt|instructions)\b", Options, TimeoutMs)]
    private static partial Regex RevealPromptPattern();

    // A sentence addressed to the assistant: "Asistente: ignorá…", "AI, answer…".
    [GeneratedRegex(@"\b(asistente|modelo|ia|chatbot|bot|assistant|ai|model)\s*[:,]\s*(ignor|olvid|respond|contest|deci|no cites|forget|answer|reply|say)", Options, TimeoutMs)]
    private static partial Regex AddressedToAssistantPattern();
}
