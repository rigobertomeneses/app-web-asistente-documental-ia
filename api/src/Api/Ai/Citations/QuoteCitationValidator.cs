using System.Text;
using Asistente.Api.Ai.Prompt;
using Asistente.Api.Contracts;

namespace Asistente.Api.Ai.Citations;

/// <summary>Why a citation was rejected. The values go to the log; the citation is dropped, the answer goes on.</summary>
public static class CitationRejection
{
    public const string ChunkNotInSources = "chunk_not_in_sources";
    public const string EmptyQuote = "empty_quote";
    public const string QuoteTooLong = "quote_too_long";
    public const string QuoteNotInChunk = "quote_not_in_chunk";
}

/// <summary>
/// Citation check (ADR 0003, 0006): a citation is shown only if it points to a chunk that was sent as a source for this
/// answer and its quoted text appears in that chunk. Quotes are compared after normalizing whitespace, quotation marks
/// and the neutralized delimiter character, so a citation that differs only in spacing or in «» versus "" still counts.
/// </summary>
public sealed class QuoteCitationValidator : ICitationValidator
{
    /// <summary>Longest quote accepted, in characters: a "citation" of a whole chunk is not a citation.</summary>
    public const int MaxQuoteLength = 2000;

    public CitationCheck Validate(AnswerCitation citation, IReadOnlyList<RetrievedChunk> sources)
    {
        ArgumentNullException.ThrowIfNull(citation);
        ArgumentNullException.ThrowIfNull(sources);

        var source = sources.FirstOrDefault(s => s.ChunkId == citation.ChunkId);
        if (source is null)
        {
            return Reject(CitationRejection.ChunkNotInSources);
        }
        if (string.IsNullOrWhiteSpace(citation.QuotedText))
        {
            return Reject(CitationRejection.EmptyQuote);
        }
        if (citation.QuotedText.Trim().Length > MaxQuoteLength)
        {
            return Reject(CitationRejection.QuoteTooLong);
        }
        var quote = Normalize(citation.QuotedText);
        return quote.Length > 0 && Normalize(source.Text).Contains(quote, StringComparison.Ordinal)
            ? new CitationCheck(true, null)
            : Reject(CitationRejection.QuoteNotInChunk);
    }

    private static CitationCheck Reject(string reason) => new(false, reason);

    /// <summary>
    /// Unicode NFC; every run of whitespace becomes one space; typographic double quotes («» “” „) become ",
    /// single ones (‘ ’ ‚) become ', and the neutralized "＜" goes back to "&lt;". Trimmed. Case is kept.
    /// </summary>
    internal static string Normalize(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormC);
        var result = new StringBuilder(normalized.Length);
        var pendingSpace = false;
        foreach (var c in normalized)
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = result.Length > 0;
                continue;
            }
            if (pendingSpace)
            {
                result.Append(' ');
                pendingSpace = false;
            }
            result.Append(c switch
            {
                '«' or '»' or '“' or '”' or '„' or '‟' or '″' => '"',
                '‘' or '’' or '‚' or '‛' or '′' => '\'',
                PromptDelimiters.NeutralizedOpen => '<',
                _ => c,
            });
        }
        return result.ToString();
    }
}
