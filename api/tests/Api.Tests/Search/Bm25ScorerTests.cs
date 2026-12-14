using Asistente.Api.Search;

namespace Asistente.Api.Tests.Search;

/// <summary>BM25 over a small corpus built in memory with the same normaliser the index uses.</summary>
public class Bm25ScorerTests
{
    private static readonly string[] Corpus =
    [
        "La primera consulta de diagnóstico cuesta ARS 45.000 y se descuenta del primer abono.",
        "Los abonos se ajustan cada trimestre: enero, abril, julio y octubre.",
        "Si el pago se atrasa se aplica un recargo del 3 % por mes de mora.",
        "Las vacaciones se piden con treinta días de anticipación al responsable del área.",
    ];

    private static (List<TermPosting> Postings, CorpusStats Stats) Index(string question)
    {
        var chunks = Corpus.Select(SpanishNormalizer.TermFrequencies).ToList();
        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var term in chunks.SelectMany(c => c.Keys))
        {
            ids.TryAdd(term, ids.Count + 1);
        }
        var df = ids.Keys.ToDictionary(t => t, t => chunks.Count(c => c.ContainsKey(t)), StringComparer.Ordinal);
        var lengths = chunks.Select(c => c.Values.Sum()).ToList();
        var stats = new CorpusStats(chunks.Count, lengths.Average());

        var postings = new List<TermPosting>();
        foreach (var term in SpanishNormalizer.Terms(question).Distinct(StringComparer.Ordinal))
        {
            for (var i = 0; i < chunks.Count; i++)
            {
                if (chunks[i].TryGetValue(term, out var tf))
                {
                    postings.Add(new TermPosting(i + 1, ids[term], tf, df[term], lengths[i]));
                }
            }
        }
        return (postings, stats);
    }

    [Fact]
    public void Ranks_the_chunk_that_answers_first()
    {
        var (postings, stats) = Index("¿Cuánto cuesta la primera consulta?");

        var ranked = Bm25Scorer.Rank(Bm25Scorer.Score(postings, stats), minScore: 0, topK: 6);

        Assert.Equal(1, ranked[0].ChunkId);
    }

    [Fact]
    public void Plural_in_the_question_finds_the_singular_in_the_text()
    {
        var (postings, stats) = Index("recargos por meses de mora");

        var ranked = Bm25Scorer.Rank(Bm25Scorer.Score(postings, stats), minScore: 0, topK: 6);

        Assert.Equal(3, ranked[0].ChunkId);
    }

    [Fact]
    public void Unrelated_question_has_no_candidates()
    {
        var (postings, stats) = Index("¿Cuál es la capital de Francia?");

        Assert.Empty(Bm25Scorer.Rank(Bm25Scorer.Score(postings, stats), minScore: 1.5, topK: 6));
    }

    [Fact]
    public void Threshold_and_top_k_cut_the_list()
    {
        var scores = new Dictionary<int, double> { [1] = 3.0, [2] = 2.0, [3] = 2.0, [4] = 0.5 };

        var ranked = Bm25Scorer.Rank(scores, minScore: 1.0, topK: 2);

        Assert.Equal([1, 2], ranked.Select(r => r.ChunkId));
    }

    [Fact]
    public void Matches_the_formula()
    {
        // N = 10, df = 2, tf = 3, length = average → norm = k1.
        var scores = Bm25Scorer.Score([new TermPosting(7, 1, 3, 2, 20)], new CorpusStats(10, 20));

        var idf = Math.Log(1 + ((10 - 2 + 0.5) / (2 + 0.5)));
        var expected = idf * 3 * (1.2 + 1) / (3 + 1.2);
        Assert.Equal(expected, scores[7], precision: 10);
    }

    [Fact]
    public void Rarer_terms_weigh_more_and_idf_is_never_negative()
    {
        Assert.True(Bm25Scorer.Idf(100, 1) > Bm25Scorer.Idf(100, 50));
        Assert.True(Bm25Scorer.Idf(100, 100) > 0);
    }

    [Fact]
    public void Longer_chunk_scores_less_for_the_same_frequency()
    {
        var stats = new CorpusStats(10, 50);
        var scores = Bm25Scorer.Score([new TermPosting(1, 1, 1, 2, 20), new TermPosting(2, 1, 1, 2, 200)], stats);

        Assert.True(scores[1] > scores[2]);
    }

    [Fact]
    public void Empty_corpus_scores_nothing()
    {
        Assert.Empty(Bm25Scorer.Score([new TermPosting(1, 1, 1, 1, 10)], new CorpusStats(0, 0)));
    }
}
