using System.Runtime.CompilerServices;
using System.Text;
using Asistente.Api.Contracts;

namespace Asistente.Api.Ai.Fake;

/// <summary>
/// Deterministic provider with no network (ADR 0002). It quotes the first sentence of the one or two best sources,
/// cites each quote with the exact text, streams the answer in small pieces and reports tokens estimated from length.
/// It shows the plumbing (events, citations, usage), not answer quality.
/// </summary>
public sealed class FakeAnswerModel(AiOptions options) : IAnswerModel
{
    public const string ModelName = "fake-model";

    private const int MaxQuoted = 2;
    private const int MaxQuoteLength = 300;

    public string Provider => AiOptions.FakeProvider;

    public string Model => ModelName;

    public async IAsyncEnumerable<AnswerEvent> StreamAsync(
        AnswerRequest request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var english = IsEnglish(request.Language);
        var quotes = request.Sources
            .Select(s => (Source: s, Quote: FirstSentence(s.Text)))
            .Where(x => x.Quote is not null)
            .Take(MaxQuoted)
            .ToList();

        var inputTokens = EstimateTokens(request.Question.Length + request.Sources.Sum(s => s.Text.Length));
        var written = new StringBuilder();

        if (quotes.Count == 0)
        {
            var text = english ? "I don't know: the documents do not answer this." : "No sé: los documentos no lo responden.";
            foreach (var piece in Pieces(text))
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                written.Append(piece);
                yield return new AnswerDelta(piece);
            }
            yield return Completed(inputTokens, written, cancellationToken);
            yield break;
        }

        var intro = english ? "According to the documents: " : "Según los documentos: ";
        var parts = new List<(string Text, AnswerCitation? Citation)> { (intro, null) };
        foreach (var (source, quote) in quotes)
        {
            var (start, length) = quote!.Value;
            var quoted = source.Text.Substring(start, length);
            parts.Add(($"«{quoted}» ", new AnswerCitation(source.ChunkId, quoted, start, start + length)));
        }

        foreach (var (text, citation) in parts)
        {
            foreach (var piece in Pieces(text))
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                await PauseAsync().ConfigureAwait(false);
                written.Append(piece);
                yield return new AnswerDelta(piece);
            }
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            if (citation is not null)
            {
                yield return citation;
            }
        }

        yield return Completed(inputTokens, written, cancellationToken);
    }

    private static AnswerCompleted Completed(int inputTokens, StringBuilder written, CancellationToken cancellationToken) =>
        new(
            cancellationToken.IsCancellationRequested ? "cancelled" : "completed",
            new TokenUsage(inputTokens, EstimateTokens(written.Length), 0, 0),
            ModelName,
            AiOptions.FakeProvider);

    private async Task PauseAsync()
    {
        if (options.FakeDelayMs > 0)
        {
            // Not cancellable on purpose: a cancelled answer still ends with a "cancelled" completion.
            await Task.Delay(options.FakeDelayMs, CancellationToken.None).ConfigureAwait(false);
        }
    }

    internal static bool IsEnglish(string? language) =>
        language is not null && language.StartsWith("en", StringComparison.OrdinalIgnoreCase);

    /// <summary>About four characters per token; good enough for a fake usage record.</summary>
    internal static int EstimateTokens(int characters) => characters <= 0 ? 0 : Math.Max(1, (characters + 3) / 4);

    /// <summary>Splits text into pieces of a few words, keeping the spaces, so the concatenation is the original text.</summary>
    internal static IEnumerable<string> Pieces(string text, int wordsPerPiece = 3)
    {
        var start = 0;
        var words = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == ' ' && ++words == wordsPerPiece)
            {
                yield return text[start..(i + 1)];
                start = i + 1;
                words = 0;
            }
        }
        if (start < text.Length)
        {
            yield return text[start..];
        }
    }

    /// <summary>
    /// Start and length of the first sentence of the first content line (headings, tables and list markers skipped).
    /// The result is an exact substring of <paramref name="text"/>, so the citation quotes it verbatim.
    /// </summary>
    internal static (int Start, int Length)? FirstSentence(string text)
    {
        var lineStart = 0;
        while (lineStart < text.Length)
        {
            var lineEnd = text.IndexOf('\n', lineStart);
            if (lineEnd < 0)
            {
                lineEnd = text.Length;
            }

            var start = lineStart;
            while (start < lineEnd && (char.IsWhiteSpace(text[start]) || text[start] is '-' or '*' or '>' or '•'))
            {
                start++;
            }
            var isSkipped = start >= lineEnd || text[start] is '#' or '|';
            if (!isSkipped)
            {
                var end = lineEnd;
                for (var i = start; i < lineEnd; i++)
                {
                    if (text[i] is '.' or '?' or '!' && (i + 1 == lineEnd || char.IsWhiteSpace(text[i + 1])))
                    {
                        end = i + 1;
                        break;
                    }
                }
                while (end > start && char.IsWhiteSpace(text[end - 1]))
                {
                    end--;
                }
                var length = Math.Min(end - start, MaxQuoteLength);
                if (length > 0)
                {
                    return (start, length);
                }
            }
            lineStart = lineEnd + 1;
        }
        return null;
    }
}
