using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Asistente.Api.Auth;
using Asistente.Api.Conversations;
using Asistente.Api.Documents;
using Asistente.Api.Seed;

namespace Asistente.Api.Tests.Infrastructure;

/// <summary>One event of the answer stream, with its JSON payload.</summary>
public sealed record StreamEvent(string Name, JsonElement Data);

/// <summary>An <see cref="HttpClient"/> on the in-memory API, optionally signed in, with the calls the tests repeat.</summary>
public sealed class ApiClient(HttpClient http, UserDto? user) : IDisposable
{
    private static readonly TimeSpan ReadyTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    public HttpClient Http { get; } = http;

    public UserDto? User { get; } = user;

    public static async Task<ApiClient> SignInAsync(ApiFactory api, string email, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(api);
        var http = api.CreateClient();
        try
        {
            using var response = await http.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, api.Password), ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var login = await response.Content.ReadFromJsonAsync<LoginResponse>(ct);
            Assert.NotNull(login);
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
            return new ApiClient(http, login.User);
        }
        catch
        {
            http.Dispose();
            throw;
        }
    }

    /// <summary>Bytes of a file of the repository's <c>corpus/</c> folder, found walking up from the test binary.</summary>
    public static byte[] CorpusFile(string fileName)
    {
        var folder = DevelopmentSeeder.ResolveCorpusPath(null, AppContext.BaseDirectory)
            ?? throw new InvalidOperationException("corpus/ folder not found above the test binary.");
        return File.ReadAllBytes(Path.Combine(folder, fileName));
    }

    public static string CorpusFolder() => DevelopmentSeeder.ResolveCorpusPath(null, AppContext.BaseDirectory)
        ?? throw new InvalidOperationException("corpus/ folder not found above the test binary.");

    public async Task<HttpResponseMessage> UploadAsync(string fileName, byte[] content, string mediaType, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        form.Add(file, "file", fileName);
        return await Http.PostAsync(new Uri("/api/v1/documents", UriKind.Relative), form, ct);
    }

    /// <summary>Uploads a corpus file (202) and polls until it leaves <c>processing</c>; fails after a bounded wait.</summary>
    public async Task<DocumentDetail> UploadCorpusFileAsync(string fileName, CancellationToken ct)
    {
        using var response = await UploadAsync(fileName, CorpusFile(fileName), "text/markdown", ct);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var summary = await response.Content.ReadFromJsonAsync<DocumentSummary>(ct);
        Assert.NotNull(summary);
        return await WaitProcessedAsync(summary.Id, ct);
    }

    public async Task<DocumentDetail> WaitProcessedAsync(int documentId, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + ReadyTimeout;
        while (true)
        {
            var detail = await Http.GetFromJsonAsync<DocumentDetail>($"/api/v1/documents/{documentId}", ct);
            Assert.NotNull(detail);
            if (detail.Status != "processing")
            {
                return detail;
            }
            Assert.True(DateTime.UtcNow < deadline, $"Document {documentId} still processing after {ReadyTimeout.TotalSeconds} s.");
            await Task.Delay(PollInterval, ct);
        }
    }

    public async Task<ConversationDto> CreateConversationAsync(CancellationToken ct)
    {
        using var response = await Http.PostAsJsonAsync("/api/v1/conversations", new CreateConversationRequest(null), ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var conversation = await response.Content.ReadFromJsonAsync<ConversationDto>(ct);
        Assert.NotNull(conversation);
        return conversation;
    }

    public Task<HttpResponseMessage> PostAskAsync(int conversationId, string question, CancellationToken ct) =>
        Http.PostAsJsonAsync($"/api/v1/conversations/{conversationId}/ask", new AskRequest(question), ct);

    /// <summary>Asks and reads the whole answer stream (the fake provider always ends it).</summary>
    public async Task<IReadOnlyList<StreamEvent>> AskAsync(int conversationId, string question, CancellationToken ct)
    {
        using var response = await PostAskAsync(conversationId, question, ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        return ParseStream(await response.Content.ReadAsStringAsync(ct));
    }

    /// <summary>Splits <c>event: name\ndata: json\n\n</c> blocks.</summary>
    public static IReadOnlyList<StreamEvent> ParseStream(string body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var events = new List<StreamEvent>();
        foreach (var block in body.Replace("\r\n", "\n", StringComparison.Ordinal).Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
        {
            string? name = null, data = null;
            foreach (var line in block.Split('\n'))
            {
                if (line.StartsWith("event: ", StringComparison.Ordinal))
                {
                    name = line["event: ".Length..];
                }
                else if (line.StartsWith("data: ", StringComparison.Ordinal))
                {
                    data = line["data: ".Length..];
                }
            }
            if (name is not null && data is not null)
            {
                using var json = JsonDocument.Parse(data);
                events.Add(new StreamEvent(name, json.RootElement.Clone()));
            }
        }
        return events;
    }

    public void Dispose() => Http.Dispose();
}
