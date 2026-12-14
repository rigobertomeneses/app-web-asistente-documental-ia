using System.Text;
using System.Text.Json;
using Asistente.Api.Errors;

namespace Asistente.Api.Conversations;

// Event payloads of the answer stream (docs/api.md, "Answer stream").

public static class AnswerStreamEvents
{
    public const string Start = "start";
    public const string Sources = "sources";
    public const string Delta = "delta";
    public const string Citation = "citation";
    public const string Usage = "usage";
    public const string Done = "done";
    public const string Error = "error";
}

public sealed record StartEventData(int MessageId, int QuestionId);

public sealed record SourceDto(int ChunkId, int DocumentId, string DocumentTitle, int? Page, double Score, bool SuspectedInstruction);

public sealed record SourcesEventData(IReadOnlyList<SourceDto> Chunks);

public sealed record DeltaEventData(string Text);

public sealed record UsageEventData(
    int InputTokens,
    int OutputTokens,
    int CacheReadTokens,
    int CacheWriteTokens,
    decimal CostUsd,
    int LatencyMs,
    string Model,
    string Provider);

public sealed record DoneEventData(int MessageId, string StopReason);

/// <summary>Where <c>AskQuestion</c> writes its events: the SSE response, or a collector in the tests and the evaluation.</summary>
public interface IAnswerStreamSink
{
    Task SendAsync(string eventName, object data, CancellationToken cancellationToken);

    /// <summary>Sends <c>error</c> with the message in the caller's language.</summary>
    Task SendErrorAsync(string code, CancellationToken cancellationToken);
}

/// <summary>Writes <c>event: name\ndata: json\n\n</c> and flushes after each event, so nothing waits in a buffer.</summary>
public sealed class ServerSentEventSink(HttpContext http) : IAnswerStreamSink
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public const string ContentType = "text/event-stream";

    /// <summary>Headers for a stream that proxies and the browser must not buffer or cache.</summary>
    public static void Prepare(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        http.Response.StatusCode = StatusCodes.Status200OK;
        http.Response.ContentType = ContentType;
        http.Response.Headers.CacheControl = "no-cache";
        http.Response.Headers["X-Accel-Buffering"] = "no";
        http.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpResponseBodyFeature>()?.DisableBuffering();
    }

    /// <summary>One event in the wire format. The JSON is single-line, so one <c>data:</c> line is enough.</summary>
    public static string Format(string eventName, object data)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);
        var json = JsonSerializer.Serialize(data, data.GetType(), Json);
        return new StringBuilder(eventName.Length + json.Length + 16)
            .Append("event: ").Append(eventName).Append('\n')
            .Append("data: ").Append(json).Append("\n\n")
            .ToString();
    }

    public async Task SendAsync(string eventName, object data, CancellationToken cancellationToken)
    {
        await http.Response.WriteAsync(Format(eventName, data), cancellationToken).ConfigureAwait(false);
        await http.Response.Body.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task SendErrorAsync(string code, CancellationToken cancellationToken) =>
        SendAsync(AnswerStreamEvents.Error, new ErrorBody(ApiErrors.Message(code, http), code), cancellationToken);
}
