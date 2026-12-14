using System.Runtime.CompilerServices;
using Asistente.Api.Contracts;
using Asistente.Api.Conversations;

namespace Asistente.Api.Tests.Ai;

internal static class Chunks
{
    public static RetrievedChunk Make(int id, string text, string title = "Política de honorarios", int? page = null) =>
        new(id, DocumentId: 10 + id, title, page, Heading: null, text, Score: 1.0);
}

/// <summary>Collects events instead of writing a response.</summary>
internal sealed class CollectingSink : IAnswerStreamSink
{
    public List<(string Name, object Data)> Events { get; } = [];

    public IEnumerable<string> Names => Events.Select(e => e.Name);

    public Task SendAsync(string eventName, object data, CancellationToken cancellationToken)
    {
        Events.Add((eventName, data));
        return Task.CompletedTask;
    }

    public Task SendErrorAsync(string code, CancellationToken cancellationToken)
    {
        Events.Add(("error", code));
        return Task.CompletedTask;
    }
}

/// <summary>A model that replays a fixed list of events and counts how often it was called.</summary>
internal sealed class ScriptedModel(params AnswerEvent[] script) : IAnswerModel
{
    public int Calls { get; private set; }

    public string Provider => "test";

    public string Model => "test-model";

    public async IAsyncEnumerable<AnswerEvent> StreamAsync(AnswerRequest request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Calls++;
        foreach (var answerEvent in script)
        {
            await Task.Yield();
            yield return answerEvent;
        }
    }
}
