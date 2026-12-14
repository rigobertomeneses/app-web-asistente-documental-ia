using System.Threading.Channels;
using Asistente.Api.Data;
using Asistente.Api.Data.Entities;
using Asistente.Api.Documents.Parsers;
using Asistente.Api.UseCases;
using Microsoft.EntityFrameworkCore;

namespace Asistente.Api.Search;

/// <summary>A document waiting to be parsed and indexed. The file lives only in memory until it is processed.</summary>
public sealed record IngestJob(int DocumentId, DocumentKind Kind, byte[] Content);

/// <summary>In-process queue between <c>POST /documents</c> (202) and <see cref="IngestWorker"/>.</summary>
public sealed class IngestChannel
{
    /// <summary>At most this many files (up to 10 MB each) wait in memory; a further upload waits for room.</summary>
    public const int Capacity = 8;

    private readonly Channel<IngestJob> channel = Channel.CreateBounded<IngestJob>(new BoundedChannelOptions(Capacity)
    {
        SingleReader = true,
        FullMode = BoundedChannelFullMode.Wait,
    });

    public ValueTask EnqueueAsync(IngestJob job, CancellationToken cancellationToken) => channel.Writer.WriteAsync(job, cancellationToken);

    public IAsyncEnumerable<IngestJob> ReadAllAsync(CancellationToken cancellationToken) => channel.Reader.ReadAllAsync(cancellationToken);
}

/// <summary>
/// Processes the queue one document at a time. On start it marks as <c>failed</c> the documents a previous process
/// left in <c>processing</c> (their file was only in memory), so they can be uploaded again.
/// </summary>
public sealed partial class IngestWorker(IngestChannel queue, IServiceScopeFactory scopes, TimeProvider clock, ILogger<IngestWorker> logger)
    : BackgroundService
{
    internal const string InterruptedReason = "La API se reinició mientras se procesaba el archivo: cargalo de nuevo.";

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await FailInterruptedAsync(clock.GetUtcNow().UtcDateTime, cancellationToken).ConfigureAwait(false);
        await base.StartAsync(cancellationToken).ConfigureAwait(false);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in queue.ReadAllAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                using var scope = scopes.CreateScope();
                var ingest = scope.ServiceProvider.GetRequiredService<IngestDocument>();
                await ingest.ProcessAsync(job, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
#pragma warning disable CA1031 // One bad document must not stop the worker; ProcessAsync already stored the failure.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogJobFailed(logger, ex, job.DocumentId);
            }
        }
    }

    private async Task FailInterruptedAsync(DateTime startedAt, CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var count = await db.Documents
                .Where(d => d.Status == DocumentStatus.Processing && d.UploadedAt < startedAt)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(d => d.Status, DocumentStatus.Failed)
                    .SetProperty(d => d.FailureReason, InterruptedReason), cancellationToken)
                .ConfigureAwait(false);
            if (count > 0)
            {
                LogInterrupted(logger, count);
            }
        }
#pragma warning disable CA1031 // A database that is not reachable yet must not keep the API from starting.
        catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
        {
            LogSweepFailed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Ingest job for document {DocumentId} failed outside the use case.")]
    private static partial void LogJobFailed(ILogger logger, Exception exception, int documentId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Count} document(s) left in processing by a previous run were marked failed.")]
    private static partial void LogInterrupted(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not check for documents left in processing.")]
    private static partial void LogSweepFailed(ILogger logger, Exception exception);
}
