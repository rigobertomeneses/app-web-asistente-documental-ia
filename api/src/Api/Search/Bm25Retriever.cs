using Asistente.Api.Contracts;
using Asistente.Api.Data;
using Asistente.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Asistente.Api.Search;

/// <summary>
/// BM25 over the <c>terms</c> / <c>chunk_terms</c> index (ADR 0001). One SQL query brings every posting of the
/// question's terms in ready, non-deleted documents together with the corpus totals; the score is computed in C#;
/// a second query reads the text of the chunks that made the cut. Nothing above the threshold → empty list.
/// </summary>
public sealed class Bm25Retriever(AppDbContext db, SearchOptions options) : IRetriever
{
    public async Task<IReadOnlyList<RetrievedChunk>> SearchAsync(string question, int topK, CancellationToken cancellationToken)
    {
        var limit = topK > 0 ? topK : options.TopK;
        var terms = SpanishNormalizer.Terms(question).Distinct(StringComparer.Ordinal).ToList();
        if (terms.Count == 0 || limit <= 0)
        {
            return [];
        }

        var rows = await db.ChunkTerms.AsNoTracking()
            .Where(ct => terms.Contains(ct.Term!.Value) && ct.Chunk!.Document!.Status == DocumentStatus.Ready)
            .Select(ct => new
            {
                ct.ChunkId,
                ct.TermId,
                ct.Frequency,
                ct.Term!.DocumentFrequency,
                ct.Chunk!.Length,
                Chunks = db.Documents.Where(d => d.Status == DocumentStatus.Ready).Sum(d => d.ChunkCount),
                Tokens = db.Documents.Where(d => d.Status == DocumentStatus.Ready).Sum(d => (long)d.TokenCount),
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        if (rows.Count == 0)
        {
            return [];
        }

        var corpus = new CorpusStats(rows[0].Chunks, rows[0].Chunks > 0 ? (double)rows[0].Tokens / rows[0].Chunks : 0);
        var postings = rows.Select(r => new TermPosting(r.ChunkId, r.TermId, r.Frequency, r.DocumentFrequency, r.Length));
        var ranked = Bm25Scorer.Rank(Bm25Scorer.Score(postings, corpus, options.K1, options.B), options.MinScore, limit);
        if (ranked.Count == 0)
        {
            return [];
        }

        var ids = ranked.Select(r => r.ChunkId).ToList();
        var chunks = await db.Chunks.AsNoTracking()
            .Where(c => ids.Contains(c.Id))
            .Select(c => new { c.Id, c.DocumentId, c.Document!.Title, c.Page, c.Heading, c.Text })
            .ToDictionaryAsync(c => c.Id, cancellationToken)
            .ConfigureAwait(false);

        return ranked
            .Where(r => chunks.ContainsKey(r.ChunkId))
            .Select(r =>
            {
                var c = chunks[r.ChunkId];
                return new RetrievedChunk(c.Id, c.DocumentId, c.Title, c.Page, c.Heading, c.Text, r.Score);
            })
            .ToList();
    }
}
