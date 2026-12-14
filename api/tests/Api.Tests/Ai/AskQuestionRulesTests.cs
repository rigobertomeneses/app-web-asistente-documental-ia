using Asistente.Api.Ai.Citations;
using Asistente.Api.Ai;
using Asistente.Api.Ai.Defaults;
using Asistente.Api.Contracts;
using Asistente.Api.Conversations;
using Asistente.Api.UseCases;
using Microsoft.Extensions.Logging.Abstractions;

namespace Asistente.Api.Tests.Ai;

public sealed class AskQuestionRulesTests
{
    private static AskQuestionAnswerer Answerer(IAnswerModel model) =>
        new(model, new QuoteCitationValidator(), NullLogger<AskQuestionAnswerer>.Instance);

    private static Task<CitationDto> Store(AnswerCitation c, RetrievedChunk s) =>
        Task.FromResult(new CitationDto(1, s.ChunkId, s.DocumentId, s.DocumentTitle, s.Page, c.QuotedText, c.StartIndex, c.EndIndex));

    [Theory]
    [InlineData(null, AskQuestion.QuestionRequired)]
    [InlineData("", AskQuestion.QuestionRequired)]
    [InlineData("   ", AskQuestion.QuestionRequired)]
    [InlineData("¿Cuánto sale?", null)]
    public void Question_must_have_text(string? question, string? expected) =>
        Assert.Equal(expected, AskQuestion.ValidateQuestion(question));

    [Fact]
    public void Question_allows_1000_characters_and_rejects_1001()
    {
        Assert.Null(AskQuestion.ValidateQuestion(new string('a', 1000)));
        Assert.Null(AskQuestion.ValidateQuestion("  " + new string('a', 1000) + "  "));
        Assert.Equal(AskQuestion.QuestionTooLong, AskQuestion.ValidateQuestion(new string('a', 1001)));
    }

    [Theory]
    [InlineData("es", AskQuestionAnswerer.NoSourcesEs)]
    [InlineData("en", AskQuestionAnswerer.NoSourcesEn)]
    public async Task Without_sources_it_answers_no_se_and_never_calls_the_model(string language, string expected)
    {
        var model = new ScriptedModel(new AnswerDelta("should not be used"));
        var sink = new CollectingSink();

        var outcome = await Answerer(model).AnswerAsync(
            new AnswerRequest("¿Qué opina del clima?", [], [], language), 1, new AnswerEmitter(sink, TestContext.Current.CancellationToken), Store, TestContext.Current.CancellationToken);

        Assert.Equal(0, model.Calls);
        Assert.Equal("no_sources", outcome.StopReason);
        Assert.Equal(expected, outcome.Text);
        Assert.Equal(new TokenUsage(0, 0, 0, 0), outcome.Tokens);
        var delta = Assert.Single(sink.Events);
        Assert.Equal(AnswerStreamEvents.Delta, delta.Name);
        Assert.Equal(expected, ((DeltaEventData)delta.Data).Text);
    }

    [Fact]
    public async Task Citations_to_chunks_that_were_not_sent_are_dropped()
    {
        var source = Chunks.Make(1, "La primera consulta cuesta ARS 45.000.");
        var model = new ScriptedModel(
            new AnswerDelta("Cuesta ARS 45.000."),
            new AnswerCitation(1, "La primera consulta cuesta ARS 45.000.", 0, 38),
            new AnswerCitation(99, "La primera consulta cuesta ARS 45.000.", 0, 38),
            new AnswerCitation(1, "Texto que no está en el fragmento.", null, null),
            new AnswerCompleted("completed", new TokenUsage(10, 5, 0, 0), "test-model", "test"));
        var sink = new CollectingSink();

        var outcome = await Answerer(model).AnswerAsync(
            new AnswerRequest("¿Cuánto cuesta?", [source], [], "es"), 1, new AnswerEmitter(sink, TestContext.Current.CancellationToken), Store, TestContext.Current.CancellationToken);

        Assert.Equal("completed", outcome.StopReason);
        Assert.Equal([AnswerStreamEvents.Delta, AnswerStreamEvents.Citation], sink.Names);
        Assert.Equal(1, ((CitationDto)sink.Events[1].Data).ChunkId);
        Assert.Equal(new TokenUsage(10, 5, 0, 0), outcome.Tokens);
    }

    [Fact]
    public async Task A_refusal_discards_the_partial_text()
    {
        var model = new ScriptedModel(
            new AnswerDelta("Parcial"),
            new AnswerCompleted("refused", new TokenUsage(10, 1, 0, 0), "test-model", "test"));

        var outcome = await Answerer(model).AnswerAsync(
            new AnswerRequest("¿?", [Chunks.Make(1, "Texto.")], [], "es"), 1, new AnswerEmitter(new CollectingSink(), TestContext.Current.CancellationToken), Store, TestContext.Current.CancellationToken);

        Assert.Equal("refused", outcome.StopReason);
        Assert.Equal("", outcome.Text);
    }

    [Fact]
    public async Task A_model_failure_is_reported_as_model_unavailable()
    {
        var outcome = await Answerer(new FailingModel()).AnswerAsync(
            new AnswerRequest("¿?", [Chunks.Make(1, "Texto.")], [], "es"), 1, new AnswerEmitter(new CollectingSink(), TestContext.Current.CancellationToken), Store, TestContext.Current.CancellationToken);

        Assert.True(outcome.ModelFailed);
    }

    [Fact]
    public async Task A_closed_connection_ends_as_cancelled()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var model = new ScriptedModel(new AnswerDelta("Hola"), new AnswerCompleted("completed", new TokenUsage(1, 1, 0, 0), "m", "p"));
        var sink = new CollectingSink();

        var outcome = await Answerer(model).AnswerAsync(
            new AnswerRequest("¿?", [Chunks.Make(1, "Texto.")], [], "es"), 1, new AnswerEmitter(sink, cts.Token), Store, cts.Token);

        Assert.Equal("cancelled", outcome.StopReason);
        Assert.Empty(sink.Events);
    }

    [Fact]
    public void A_conversation_title_is_the_first_words_of_the_question()
    {
        Assert.Equal("¿Cuánto cuesta la primera consulta?", ConversationService.TitleFromQuestion("  ¿Cuánto cuesta la primera consulta?  "));
        Assert.Equal("uno dos tres cuatro cinco seis siete ocho…", ConversationService.TitleFromQuestion("uno dos tres cuatro cinco seis siete ocho nueve"));
    }

    private sealed class FailingModel : IAnswerModel
    {
        public string Provider => "test";

        public string Model => "test-model";

        public IAsyncEnumerable<AnswerEvent> StreamAsync(AnswerRequest request, CancellationToken cancellationToken) =>
            throw new ModelUnavailableException("down");
    }
}
