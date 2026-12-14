using Asistente.Api.Conversations;

namespace Asistente.Eval;

/// <summary>Collects the answer stream in memory instead of writing it to an HTTP response.</summary>
internal sealed class CollectingSink : IAnswerStreamSink
{
    private readonly System.Text.StringBuilder text = new();

    public string Text => text.ToString();

    public int SourceCount { get; private set; }

    public List<CitationDto> Citations { get; } = [];

    public UsageEventData? Usage { get; private set; }

    public string? StopReason { get; private set; }

    public string? ErrorCode { get; private set; }

    public Task SendAsync(string eventName, object data, CancellationToken cancellationToken)
    {
        switch (data)
        {
            case SourcesEventData sources:
                SourceCount = sources.Chunks.Count;
                break;
            case DeltaEventData delta:
                text.Append(delta.Text);
                break;
            case CitationDto citation:
                Citations.Add(citation);
                break;
            case UsageEventData usage:
                Usage = usage;
                break;
            case DoneEventData done:
                StopReason = done.StopReason;
                break;
        }
        return Task.CompletedTask;
    }

    public Task SendErrorAsync(string code, CancellationToken cancellationToken)
    {
        ErrorCode = code;
        return Task.CompletedTask;
    }
}
