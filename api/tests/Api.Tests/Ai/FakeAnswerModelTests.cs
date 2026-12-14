using Asistente.Api.Ai;
using Asistente.Api.Ai.Fake;
using Asistente.Api.Contracts;

namespace Asistente.Api.Tests.Ai;

public sealed class FakeAnswerModelTests
{
    private static readonly FakeAnswerModel Model = new(new AiOptions { FakeDelayMs = 0 });

    private static async Task<List<AnswerEvent>> RunAsync(AnswerRequest request, CancellationToken ct)
    {
        var events = new List<AnswerEvent>();
        await foreach (var e in Model.StreamAsync(request, ct))
        {
            events.Add(e);
        }
        return events;
    }

    private static AnswerRequest Request(string language, params RetrievedChunk[] sources) =>
        new("¿Cuánto cuesta la primera consulta?", sources, [], language);

    [Fact]
    public async Task Quotes_the_first_sentence_of_the_two_best_sources_and_cites_them_verbatim()
    {
        var first = Chunks.Make(1, "## 2. Primera consulta\n\nLa primera consulta cuesta ARS 45.000. Se descuenta del abono.");
        var second = Chunks.Make(2, "Los abonos se ajustan cada trimestre. El tope es 12 %.");
        var third = Chunks.Make(3, "Este no se cita.");

        var events = await RunAsync(Request("es", first, second, third), TestContext.Current.CancellationToken);

        var citations = events.OfType<AnswerCitation>().ToList();
        Assert.Equal([1, 2], citations.Select(c => c.ChunkId));
        Assert.Equal("La primera consulta cuesta ARS 45.000.", citations[0].QuotedText);
        Assert.Equal("Los abonos se ajustan cada trimestre.", citations[1].QuotedText);
        foreach (var (citation, source) in citations.Zip([first, second]))
        {
            Assert.Equal(citation.QuotedText, source.Text[citation.StartIndex!.Value..citation.EndIndex!.Value]);
        }

        var text = string.Concat(events.OfType<AnswerDelta>().Select(d => d.Text));
        Assert.StartsWith("Según los documentos:", text, StringComparison.Ordinal);
        Assert.Contains(citations[0].QuotedText, text, StringComparison.Ordinal);
        Assert.True(events.OfType<AnswerDelta>().Count() > 1, "the answer arrives in several pieces");
    }

    [Fact]
    public async Task Ends_with_exactly_one_completion_with_estimated_tokens()
    {
        var events = await RunAsync(Request("es", Chunks.Make(1, "La primera consulta cuesta ARS 45.000.")), TestContext.Current.CancellationToken);

        var completed = Assert.Single(events.OfType<AnswerCompleted>());
        Assert.Same(completed, events[^1]);
        Assert.Equal("completed", completed.StopReason);
        Assert.Equal("fake-model", completed.Model);
        Assert.Equal("fake", completed.Provider);
        Assert.True(completed.Usage.InputTokens > 0);
        Assert.True(completed.Usage.OutputTokens > 0);
        Assert.Equal(0, completed.Usage.CacheReadTokens);
    }

    [Fact]
    public async Task Is_deterministic()
    {
        var request = Request("en", Chunks.Make(1, "The first meeting costs ARS 45.000. It is discounted."));

        var a = await RunAsync(request, TestContext.Current.CancellationToken);
        var b = await RunAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(a, b);
        var text = string.Concat(a.OfType<AnswerDelta>().Select(d => d.Text));
        Assert.StartsWith("According to the documents:", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_quotable_text_says_it_does_not_know_and_cites_nothing()
    {
        var events = await RunAsync(Request("es", Chunks.Make(1, "## Solo un título\n| a | b |")), TestContext.Current.CancellationToken);

        Assert.Empty(events.OfType<AnswerCitation>());
        Assert.StartsWith("No sé", string.Concat(events.OfType<AnswerDelta>().Select(d => d.Text)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_cancelled_token_ends_with_a_cancelled_completion()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var events = await RunAsync(Request("es", Chunks.Make(1, "La primera consulta cuesta ARS 45.000.")), cts.Token);

        Assert.Empty(events.OfType<AnswerDelta>());
        Assert.Equal("cancelled", Assert.Single(events.OfType<AnswerCompleted>()).StopReason);
    }

    [Theory]
    [InlineData("# Título\n- Primer punto. Segundo.", "Primer punto.")]
    [InlineData("Una línea sin punto final", "Una línea sin punto final")]
    [InlineData("¿Se cobra? Sí, se cobra.", "¿Se cobra?")]
    [InlineData("Monto ARS 45.000 por mes. Fin.", "Monto ARS 45.000 por mes.")]
    public void FirstSentence_skips_headings_and_list_markers(string text, string expected)
    {
        var span = FakeAnswerModel.FirstSentence(text);

        Assert.NotNull(span);
        Assert.Equal(expected, text.Substring(span.Value.Start, span.Value.Length));
    }

    [Fact]
    public void Pieces_rebuild_the_original_text()
    {
        const string text = "Según los documentos: «La primera consulta cuesta ARS 45.000.» ";

        Assert.Equal(text, string.Concat(FakeAnswerModel.Pieces(text)));
    }
}
