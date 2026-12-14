namespace Asistente.Api.Search;

/// <summary>Search settings, section <c>Search</c> (<c>Search__TopK</c>, <c>Search__MinScore</c>, …).</summary>
public sealed class SearchOptions
{
    /// <summary>Chunks returned when the caller does not ask for a number.</summary>
    public int TopK { get; set; } = 6;

    /// <summary>
    /// A chunk below this BM25 score is not a source. 1.5 is about one distinctive question term found in a chunk
    /// (a term present in fewer than about one chunk in five); a chunk that only shares very common words stays
    /// below it. It is a design value, tuned against the evaluation set (ADR 0001), not derived.
    /// </summary>
    public double MinScore { get; set; } = 1.5;

    public double K1 { get; set; } = 1.2;

    public double B { get; set; } = 0.75;
}

/// <summary>One posting: how often a term appears in a chunk, with what BM25 needs about both.</summary>
public sealed record TermPosting(int ChunkId, int TermId, int Frequency, int DocumentFrequency, int ChunkLength);

/// <summary>Corpus totals: indexed chunks of ready documents and their average length in terms.</summary>
public sealed record CorpusStats(int ChunkCount, double AverageLength);

public sealed record ScoredChunk(int ChunkId, double Score);

/// <summary>
/// Okapi BM25, pure and in memory so it can be tested without a database:
/// <c>score = Σ idf(t) · tf·(k1+1) / (tf + k1·(1 − b + b·len/avgLen))</c>, with
/// <c>idf(t) = ln(1 + (N − df + 0.5) / (df + 0.5))</c> (never negative). Each question term counts once.
/// </summary>
public static class Bm25Scorer
{
    public static double Idf(int chunkCount, int documentFrequency) =>
        Math.Log(1 + ((chunkCount - documentFrequency + 0.5) / (documentFrequency + 0.5)));

    public static Dictionary<int, double> Score(IEnumerable<TermPosting> postings, CorpusStats corpus, double k1 = 1.2, double b = 0.75)
    {
        ArgumentNullException.ThrowIfNull(postings);
        ArgumentNullException.ThrowIfNull(corpus);
        var scores = new Dictionary<int, double>();
        if (corpus.ChunkCount <= 0)
        {
            return scores;
        }
        var averageLength = corpus.AverageLength > 0 ? corpus.AverageLength : 1;
        foreach (var p in postings)
        {
            if (p.Frequency <= 0)
            {
                continue;
            }
            var idf = Idf(corpus.ChunkCount, Math.Min(p.DocumentFrequency, corpus.ChunkCount));
            var tf = p.Frequency;
            var norm = k1 * (1 - b + (b * p.ChunkLength / averageLength));
            scores[p.ChunkId] = scores.GetValueOrDefault(p.ChunkId) + (idf * tf * (k1 + 1) / (tf + norm));
        }
        return scores;
    }

    /// <summary>Best first (ties by chunk id, so the order is stable), only scores at or above the threshold.</summary>
    public static IReadOnlyList<ScoredChunk> Rank(IReadOnlyDictionary<int, double> scores, double minScore, int topK)
    {
        ArgumentNullException.ThrowIfNull(scores);
        return scores
            .Where(s => s.Value >= minScore)
            .OrderByDescending(s => s.Value)
            .ThenBy(s => s.Key)
            .Take(Math.Max(topK, 0))
            .Select(s => new ScoredChunk(s.Key, s.Value))
            .ToList();
    }
}
