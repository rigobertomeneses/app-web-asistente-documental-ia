using System.Security.Cryptography;
using Asistente.Api.Data;
using Asistente.Api.Data.Entities;
using Asistente.Api.Documents.Parsers;
using Asistente.Api.Search;
using Microsoft.EntityFrameworkCore;

namespace Asistente.Api.UseCases;

/// <summary>A file to load. <paramref name="Title"/> is optional; the uploader must exist.</summary>
public sealed record IngestUpload(string FileName, string? MediaType, string? Title, byte[] Content, int UploadedById);

/// <summary>
/// Result of starting an ingest: the stored document, or an HTTP status and error code
/// (<c>file_too_large</c>, <c>unsupported_file_type</c>, <c>duplicate_document</c>, <c>validation_failed</c>).
/// </summary>
public sealed record IngestOutcome(Document? Document, int StatusCode, string? ErrorCode)
{
    public bool Succeeded => Document is not null;

    internal static IngestOutcome Fail(int statusCode, string code) => new(null, statusCode, code);
}

/// <summary>
/// Loads a document (RQ-1, ADR 0001): checks size and real type, refuses a file already loaded (SHA-256 among the
/// non-deleted documents), stores it as <c>processing</c>, and then parses → chunks → normalises → indexes in one
/// transaction. Any failure leaves the document <c>failed</c> with a reason and nothing from it indexed.
/// <see cref="StartAsync"/> queues the work (the endpoint answers 202); <see cref="IngestNowAsync"/> does it inline
/// (seed data, tests).
/// </summary>
public sealed partial class IngestDocument(
    AppDbContext db,
    InvertedIndex index,
    IngestChannel queue,
    TimeProvider clock,
    ILogger<IngestDocument> logger)
{
    public const long MaxFileBytes = 10L * 1024 * 1024;
    public const int MaxTitleLength = 200;

    internal const string NoTextReason = "El archivo no tiene texto para indexar (por ejemplo, un PDF escaneado sin texto).";
    internal const string IndexFailedReason = "Falló el indexado y no quedó nada guardado: probá cargarlo de nuevo.";

    /// <summary>Validates and stores the document, then queues it for the background worker.</summary>
    public async Task<IngestOutcome> StartAsync(IngestUpload upload, CancellationToken cancellationToken)
    {
        var (outcome, kind) = await CreateAsync(upload, cancellationToken).ConfigureAwait(false);
        if (outcome.Document is { } document)
        {
            await queue.EnqueueAsync(new IngestJob(document.Id, kind, upload.Content), cancellationToken).ConfigureAwait(false);
        }
        return outcome;
    }

    /// <summary>Validates, stores and indexes before returning; the document comes back <c>ready</c> or <c>failed</c>.</summary>
    public async Task<IngestOutcome> IngestNowAsync(IngestUpload upload, CancellationToken cancellationToken)
    {
        var (outcome, kind) = await CreateAsync(upload, cancellationToken).ConfigureAwait(false);
        if (outcome.Document is not { } document)
        {
            return outcome;
        }
        await ProcessAsync(new IngestJob(document.Id, kind, upload.Content), cancellationToken).ConfigureAwait(false);
        var stored = await db.Documents.AsNoTracking().FirstAsync(d => d.Id == document.Id, cancellationToken).ConfigureAwait(false);
        return outcome with { Document = stored };
    }

    /// <summary>Parse, chunk, normalise and index one queued document. Never throws for a bad file: it stores the failure.</summary>
    public async Task ProcessAsync(IngestJob job, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        List<IndexedChunk> chunks;
        int? pageCount;
        try
        {
            var parsed = DocumentParser.Parse(job.Kind, job.Content);
            pageCount = parsed.PageCount;
            chunks = Chunker.Split(parsed.Sections)
                .Select(d => new IndexedChunk(d, SpanishNormalizer.TermFrequencies(d.Heading + "\n" + d.Text)))
                .ToList();
        }
        catch (DocumentParseException ex)
        {
            LogParseFailed(logger, ex, job.DocumentId);
            await MarkFailedAsync(job.DocumentId, ex.Message, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (chunks.Count == 0 || chunks.All(c => c.Terms.Count == 0))
        {
            await MarkFailedAsync(job.DocumentId, NoTextReason, cancellationToken).ConfigureAwait(false);
            return;
        }

        try
        {
            var written = await index.WriteAsync(job.DocumentId, pageCount, chunks, cancellationToken).ConfigureAwait(false);
            if (written)
            {
                LogIndexed(logger, job.DocumentId, chunks.Count);
            }
            else
            {
                LogSkipped(logger, job.DocumentId);
            }
        }
#pragma warning disable CA1031 // The transaction rolled back; the reason is stored on the document instead of thrown.
        catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
        {
            LogIndexFailed(logger, ex, job.DocumentId);
            db.ChangeTracker.Clear();
            await MarkFailedAsync(job.DocumentId, IndexFailedReason, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<(IngestOutcome Outcome, DocumentKind Kind)> CreateAsync(IngestUpload upload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(upload);
        ArgumentNullException.ThrowIfNull(upload.Content);
        if (upload.Content.LongLength > MaxFileBytes)
        {
            return (IngestOutcome.Fail(StatusCodes.Status413PayloadTooLarge, "file_too_large"), default);
        }
        if (upload.Content.Length == 0)
        {
            return (IngestOutcome.Fail(StatusCodes.Status422UnprocessableEntity, "validation_failed"), default);
        }
        var type = DocumentTypes.Detect(upload.FileName, upload.MediaType, upload.Content);
        if (type is null)
        {
            return (IngestOutcome.Fail(StatusCodes.Status415UnsupportedMediaType, "unsupported_file_type"), default);
        }

        var sha = Convert.ToHexStringLower(SHA256.HashData(upload.Content));
        var now = clock.GetUtcNow().UtcDateTime;
        var existing = await db.Documents.AsNoTracking()
            .Where(d => d.Sha256 == sha)
            .Select(d => new { d.Id, d.Status })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (existing is not null)
        {
            if (existing.Status != DocumentStatus.Failed)
            {
                return (IngestOutcome.Fail(StatusCodes.Status409Conflict, "duplicate_document"), default);
            }
            // A failed copy holds nothing in the index; retire it so the same file can be loaded again.
            await db.Documents.Where(d => d.Id == existing.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.DeletedAt, now), cancellationToken)
                .ConfigureAwait(false);
        }

        var fileName = Clamp(Path.GetFileName(upload.FileName.Replace('\\', '/')), 260);
        var document = new Document
        {
            Title = Clamp(ChooseTitle(upload, type.Kind, fileName), MaxTitleLength),
            FileName = fileName,
            MediaType = type.MediaType,
            SizeBytes = upload.Content.LongLength,
            Sha256 = sha,
            Status = DocumentStatus.Processing,
            UploadedById = upload.UploadedById,
            UploadedAt = now,
        };
        db.Documents.Add(document);
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // Two uploads of the same file at once: the filtered unique index lets only one in.
            if (await IsDuplicateAsync(sha, document, cancellationToken).ConfigureAwait(false))
            {
                return (IngestOutcome.Fail(StatusCodes.Status409Conflict, "duplicate_document"), default);
            }
            throw;
        }
        return (new IngestOutcome(document, StatusCodes.Status202Accepted, null), type.Kind);
    }

    private async Task<bool> IsDuplicateAsync(string sha, Document pending, CancellationToken cancellationToken)
    {
        db.Entry(pending).State = EntityState.Detached;
        return await db.Documents.AsNoTracking().AnyAsync(d => d.Sha256 == sha, cancellationToken).ConfigureAwait(false);
    }

    private static string ChooseTitle(IngestUpload upload, DocumentKind kind, string fileName)
    {
        if (!string.IsNullOrWhiteSpace(upload.Title))
        {
            return upload.Title.Trim();
        }
        if (kind is DocumentKind.Markdown or DocumentKind.PlainText
            && MarkdownParser.FindTitle(TextDecoder.Decode(upload.Content)) is { Length: > 0 } heading)
        {
            return heading;
        }
        var name = Path.GetFileNameWithoutExtension(fileName);
        return name.Length > 0 ? name : fileName;
    }

    private async Task MarkFailedAsync(int documentId, string reason, CancellationToken cancellationToken) =>
        await db.Documents
            .Where(d => d.Id == documentId && d.Status == DocumentStatus.Processing)
            .ExecuteUpdateAsync(s => s
                .SetProperty(d => d.Status, DocumentStatus.Failed)
                .SetProperty(d => d.FailureReason, Clamp(reason, 500)), cancellationToken)
            .ConfigureAwait(false);

    private static string Clamp(string value, int max) => value.Length <= max ? value : value[..max];

    [LoggerMessage(Level = LogLevel.Information, Message = "Document {DocumentId} indexed with {Chunks} chunks.")]
    private static partial void LogIndexed(ILogger logger, int documentId, int chunks);

    [LoggerMessage(Level = LogLevel.Information, Message = "Document {DocumentId} was deleted or is no longer processing; nothing indexed.")]
    private static partial void LogSkipped(ILogger logger, int documentId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Document {DocumentId} could not be parsed.")]
    private static partial void LogParseFailed(ILogger logger, Exception exception, int documentId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Document {DocumentId} could not be indexed; transaction rolled back.")]
    private static partial void LogIndexFailed(ILogger logger, Exception exception, int documentId);
}
