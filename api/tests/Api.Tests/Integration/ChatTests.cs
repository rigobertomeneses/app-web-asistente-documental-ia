using System.Net;
using System.Net.Http.Json;
using Asistente.Api.Conversations;
using Asistente.Api.Documents;
using Asistente.Api.Errors;
using Asistente.Api.Tests.Infrastructure;

namespace Asistente.Api.Tests.Integration;

/// <summary>The answer stream end to end with the fake provider: events, citations and who may read a conversation.</summary>
public sealed class ChatTests(ApiFactory api) : DatabaseTest(api)
{
    private const string Corpus = "02-politica-de-honorarios.md";
    private const string Question = "¿Cuánto cuesta la primera consulta de diagnóstico?";

    // Made-up words: no term of the corpus matches, so nothing passes the relevance threshold.
    private const string QuestionWithoutSources = "¿Qué dice el zorblax sobre los qwimpos?";

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        using var owner = await SignInAsync(ApiFactory.OwnerEmail);
        var document = await owner.UploadCorpusFileAsync(Corpus, Ct);
        Assert.Equal("ready", document.Status);
    }

    [Fact]
    public async Task A_question_streams_start_sources_delta_citation_usage_done_in_order()
    {
        using var staff = await SignInAsync(ApiFactory.StaffEmail);
        var conversation = await staff.CreateConversationAsync(Ct);

        var events = await staff.AskAsync(conversation.Id, Question, Ct);

        var names = events.Select(e => e.Name).ToList();
        Assert.Equal(["start", "sources", "delta", "citation", "usage", "done"], names.Distinct().ToList());
        Assert.Equal("start", names[0]);
        Assert.Equal("sources", names[1]);
        Assert.Equal("usage", names[^2]);
        Assert.Equal("done", names[^1]);
        Assert.Single(names, n => n == "usage");
        Assert.Single(names, n => n == "done");
        Assert.DoesNotContain("error", names);
        Assert.True(names.IndexOf("delta") < names.IndexOf("citation"));

        var start = events[0].Data;
        var done = events[^1].Data;
        Assert.Equal(start.GetProperty("messageId").GetInt32(), done.GetProperty("messageId").GetInt32());
        Assert.Equal("completed", done.GetProperty("stopReason").GetString());

        var usage = events[^2].Data;
        Assert.Equal("fake", usage.GetProperty("provider").GetString());
        Assert.Equal(0m, usage.GetProperty("costUsd").GetDecimal());
    }

    [Fact]
    public async Task Every_citation_points_to_a_listed_source_and_quotes_its_text()
    {
        using var staff = await SignInAsync(ApiFactory.StaffEmail);
        var conversation = await staff.CreateConversationAsync(Ct);

        var events = await staff.AskAsync(conversation.Id, Question, Ct);

        var sources = events.Single(e => e.Name == "sources").Data.GetProperty("chunks").EnumerateArray()
            .Select(c => c.GetProperty("chunkId").GetInt32())
            .ToHashSet();
        Assert.NotEmpty(sources);
        var citations = events.Where(e => e.Name == "citation").Select(e => e.Data).ToList();
        Assert.NotEmpty(citations);
        foreach (var citation in citations)
        {
            var chunkId = citation.GetProperty("chunkId").GetInt32();
            Assert.Contains(chunkId, sources);
            var chunk = await staff.Http.GetFromJsonAsync<ChunkDto>($"/api/v1/chunks/{chunkId}", Ct);
            Assert.NotNull(chunk);
            var quoted = citation.GetProperty("quotedText").GetString();
            Assert.False(string.IsNullOrEmpty(quoted));
            Assert.Contains(quoted, chunk.Text, StringComparison.Ordinal);
            Assert.Equal(chunk.DocumentId, citation.GetProperty("documentId").GetInt32());
        }

        // The stored answer keeps the same citations.
        var stored = await staff.Http.GetFromJsonAsync<ConversationDto>($"/api/v1/conversations/{conversation.Id}", Ct);
        var answer = Assert.Single(stored!.Messages!, m => m.Role == "assistant");
        Assert.Equal(citations.Count, answer.Citations.Count);
        Assert.All(answer.Citations, c => Assert.Contains(c.ChunkId!.Value, sources));
    }

    [Fact]
    public async Task A_question_the_documents_do_not_answer_ends_with_no_sources()
    {
        using var staff = await SignInAsync(ApiFactory.StaffEmail);
        var conversation = await staff.CreateConversationAsync(Ct);

        var events = await staff.AskAsync(conversation.Id, QuestionWithoutSources, Ct);

        Assert.Empty(events.Single(e => e.Name == "sources").Data.GetProperty("chunks").EnumerateArray());
        Assert.DoesNotContain(events, e => e.Name == "citation");
        Assert.Equal("done", events[^1].Name);
        Assert.Equal("no_sources", events[^1].Data.GetProperty("stopReason").GetString());
    }

    [Fact]
    public async Task Another_user_gets_403_on_the_conversation()
    {
        using var staff = await SignInAsync(ApiFactory.StaffEmail);
        var conversation = await staff.CreateConversationAsync(Ct);
        await staff.AskAsync(conversation.Id, Question, Ct);
        using var other = await SignInAsync(ApiFactory.OtherStaffEmail);
        using var owner = await SignInAsync(ApiFactory.OwnerEmail);

        using var read = await other.Http.GetAsync(new Uri($"/api/v1/conversations/{conversation.Id}", UriKind.Relative), Ct);
        using var ask = await other.PostAskAsync(conversation.Id, Question, Ct);
        using var delete = await other.Http.DeleteAsync(new Uri($"/api/v1/conversations/{conversation.Id}", UriKind.Relative), Ct);
        using var ownerRead = await owner.Http.GetAsync(new Uri($"/api/v1/conversations/{conversation.Id}", UriKind.Relative), Ct);

        foreach (var response in new[] { read, ask, delete, ownerRead })
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            var error = await response.Content.ReadFromJsonAsync<ErrorBody>(Ct);
            Assert.Equal("forbidden", error?.Code);
        }
        var list = await other.Http.GetFromJsonAsync<PageDto<ConversationDto>>("/api/v1/conversations", Ct);
        Assert.Equal(0, list?.Total);
        var mine = await staff.Http.GetFromJsonAsync<ConversationDto>($"/api/v1/conversations/{conversation.Id}", Ct);
        Assert.Equal(2, mine?.Messages?.Count);
    }
}
