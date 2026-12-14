using Asistente.Api.Data;
using Asistente.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Asistente.Api.Search;

/// <summary>A chunk to index: its draft and its term frequencies after normalisation.</summary>
public sealed record IndexedChunk(ChunkDraft Draft, IReadOnlyDictionary<string, int> Terms);

/// <summary>
/// Serialises every write to the index inside this process (ingest and delete), so <c>document_frequency</c> is read
/// and written by one writer at a time. One API process per database is assumed.
/// </summary>
public sealed class IndexWriteLock : IDisposable
{
    private readonly SemaphoreSlim semaphore = new(1, 1);

    public async Task<IDisposable> AcquireAsync(CancellationToken cancellationToken)
    {
        await semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        return new Releaser(semaphore);
    }

    public void Dispose() => semaphore.Dispose();

    private sealed class Releaser(SemaphoreSlim semaphore) : IDisposable
    {
        private int released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref released, 1) == 0)
            {
                semaphore.Release();
            }
        }
    }
}

/// <summary>Writes and removes a document's postings in <c>terms</c> and <c>chunk_terms</c> (docs/database.md).</summary>
public sealed class InvertedIndex(AppDbContext db, IndexWriteLock writeLock)
{
    private const int LookupBatch = 500;

    /// <summary>
    /// Stores the chunks, upserts the terms, inserts the postings, raises <c>document_frequency</c> and marks the
    /// document <c>ready</c>, all in one transaction. Returns false (and writes nothing) when the document is no longer
    /// <c>processing</c>, for example because it was deleted while it waited in the queue.
    /// </summary>
    public async Task<bool> WriteAsync(int documentId, int? pageCount, IReadOnlyList<IndexedChunk> chunks, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chunks);
        using var held = await writeLock.AcquireAsync(cancellationToken).ConfigureAwait(false);
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            var document = await db.Documents
                .FirstOrDefaultAsync(d => d.Id == documentId && d.Status == DocumentStatus.Processing, cancellationToken)
                .ConfigureAwait(false);
            if (document is null)
            {
                return false;
            }

            var terms = await LoadOrCreateTermsAsync(chunks.SelectMany(c => c.Terms.Keys), cancellationToken).ConfigureAwait(false);
            var totalLength = 0;
            foreach (var item in chunks)
            {
                // Two normalised values can be the same row under the column collation: merge them per term entity.
                var postings = new Dictionary<Term, int>(ReferenceEqualityComparer.Instance);
                foreach (var (value, frequency) in item.Terms)
                {
                    var term = terms[value];
                    postings[term] = postings.GetValueOrDefault(term) + frequency;
                }

                var length = postings.Values.Sum();
                totalLength += length;
                var chunk = new Chunk
                {
                    DocumentId = documentId,
                    Ordinal = item.Draft.Ordinal,
                    Page = item.Draft.Page,
                    Heading = Truncate(item.Draft.Heading, 300),
                    Text = item.Draft.Text,
                    Length = length,
                };
                db.Chunks.Add(chunk);
                foreach (var (term, frequency) in postings)
                {
                    term.DocumentFrequency++;
                    db.ChunkTerms.Add(new ChunkTerm { Term = term, Chunk = chunk, Frequency = (short)Math.Min(frequency, short.MaxValue) });
                }
            }

            document.Status = DocumentStatus.Ready;
            document.FailureReason = null;
            document.PageCount = pageCount;
            document.ChunkCount = chunks.Count;
            document.TokenCount = totalLength;
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
    }

    /// <summary>
    /// Soft delete: lowers <c>document_frequency</c>, deletes the document's postings and sets <c>deleted_at</c>, in one
    /// transaction. Chunks stay, so stored citations keep their text. Returns false when the document does not exist.
    /// </summary>
    public async Task<bool> RemoveAsync(int documentId, DateTime deletedAt, CancellationToken cancellationToken)
    {
        using var held = await writeLock.AcquireAsync(cancellationToken).ConfigureAwait(false);
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            if (!await db.Documents.AnyAsync(d => d.Id == documentId, cancellationToken).ConfigureAwait(false))
            {
                return false;
            }

            await db.Terms
                .Where(t => db.ChunkTerms.Any(ct => ct.TermId == t.Id && ct.Chunk!.DocumentId == documentId))
                .ExecuteUpdateAsync(s => s.SetProperty(
                    t => t.DocumentFrequency,
                    t => t.DocumentFrequency - db.ChunkTerms.Count(ct => ct.TermId == t.Id && ct.Chunk!.DocumentId == documentId)),
                    cancellationToken)
                .ConfigureAwait(false);
            await db.ChunkTerms
                .Where(ct => ct.Chunk!.DocumentId == documentId)
                .ExecuteDeleteAsync(cancellationToken)
                .ConfigureAwait(false);
            await db.Documents
                .Where(d => d.Id == documentId)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.DeletedAt, deletedAt), cancellationToken)
                .ConfigureAwait(false);

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
    }

    /// <summary>Existing terms by value, plus new tracked ones (frequency 0) for the values not stored yet.</summary>
    private async Task<Dictionary<string, Term>> LoadOrCreateTermsAsync(IEnumerable<string> values, CancellationToken cancellationToken)
    {
        // Matches the column collation (case and accent insensitive), so a value the database considers equal to a
        // stored one reuses that row instead of breaking the unique index.
        var comparer = StringComparer.Create(System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace | System.Globalization.CompareOptions.IgnoreWidth);
        var distinct = values.Distinct(StringComparer.Ordinal).ToList();
        var byCollation = new Dictionary<string, Term>(comparer);
        foreach (var batch in distinct.Chunk(LookupBatch))
        {
            var found = await db.Terms.Where(t => batch.Contains(t.Value)).ToListAsync(cancellationToken).ConfigureAwait(false);
            foreach (var term in found)
            {
                byCollation.TryAdd(term.Value, term);
            }
        }

        var result = new Dictionary<string, Term>(StringComparer.Ordinal);
        foreach (var value in distinct)
        {
            if (!byCollation.TryGetValue(value, out var term))
            {
                term = new Term { Value = value, DocumentFrequency = 0 };
                db.Terms.Add(term);
                byCollation[value] = term;
            }
            result[value] = term;
        }
        return result;
    }

    private static string? Truncate(string? value, int max) =>
        value is null || value.Length <= max ? value : value[..max];
}
