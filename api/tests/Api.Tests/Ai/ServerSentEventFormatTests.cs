using Asistente.Api.Conversations;

namespace Asistente.Api.Tests.Ai;

public sealed class ServerSentEventFormatTests
{
    [Fact]
    public void An_event_is_its_name_one_data_line_and_a_blank_line()
    {
        var wire = ServerSentEventSink.Format(AnswerStreamEvents.Delta, new DeltaEventData("Hola"));

        Assert.Equal("event: delta\ndata: {\"text\":\"Hola\"}\n\n", wire);
    }

    [Fact]
    public void Payloads_are_camel_case_json()
    {
        var wire = ServerSentEventSink.Format(AnswerStreamEvents.Start, new StartEventData(MessageId: 8, QuestionId: 7));

        Assert.Equal("event: start\ndata: {\"messageId\":8,\"questionId\":7}\n\n", wire);
    }

    [Fact]
    public void Text_with_line_breaks_stays_on_one_data_line()
    {
        var wire = ServerSentEventSink.Format(AnswerStreamEvents.Delta, new DeltaEventData("uno\ndos"));

        var lines = wire.Split('\n');
        Assert.Equal(4, lines.Length);
        Assert.Equal("data: {\"text\":\"uno\\ndos\"}", lines[1]);
    }

    [Fact]
    public void Done_carries_the_stop_reason()
    {
        var wire = ServerSentEventSink.Format(AnswerStreamEvents.Done, new DoneEventData(8, "no_sources"));

        Assert.Equal("event: done\ndata: {\"messageId\":8,\"stopReason\":\"no_sources\"}\n\n", wire);
    }
}
