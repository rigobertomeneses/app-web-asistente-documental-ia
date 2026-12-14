using System.Net;
using System.Net.Http.Json;
using Asistente.Api.Documents;
using Asistente.Api.Errors;
using Asistente.Api.Tests.Infrastructure;

namespace Asistente.Api.Tests.Integration;

public sealed class DocumentTests(ApiFactory api) : DatabaseTest(api)
{
    private const string Corpus = "02-politica-de-honorarios.md";

    [Fact]
    public async Task An_uploaded_markdown_file_becomes_ready_and_is_listed()
    {
        using var owner = await SignInAsync(ApiFactory.OwnerEmail);

        var document = await owner.UploadCorpusFileAsync(Corpus, Ct);

        Assert.Equal("ready", document.Status);
        Assert.True(document.ChunkCount > 0);
        Assert.Null(document.FailureReason);
        Assert.Equal("Política de honorarios y ajustes", document.Title);

        using var staff = await SignInAsync(ApiFactory.StaffEmail);
        var page = await staff.Http.GetFromJsonAsync<PageOf<DocumentSummary>>("/api/v1/documents", Ct);
        Assert.NotNull(page);
        var listed = Assert.Single(page.Items);
        Assert.Equal(document.Id, listed.Id);
        Assert.Equal("ready", listed.Status);
        Assert.Equal(Corpus, listed.FileName);

        var chunks = await staff.Http.GetFromJsonAsync<PageOf<ChunkDto>>($"/api/v1/documents/{document.Id}/chunks", Ct);
        Assert.Equal(document.ChunkCount, chunks?.Total);
    }

    [Fact]
    public async Task The_same_file_twice_is_a_409_duplicate()
    {
        using var owner = await SignInAsync(ApiFactory.OwnerEmail);
        await owner.UploadCorpusFileAsync(Corpus, Ct);

        using var response = await owner.UploadAsync("copia.md", ApiClient.CorpusFile(Corpus), "text/markdown", Ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorBody>(Ct);
        Assert.Equal("duplicate_document", error?.Code);
    }

    [Fact]
    public async Task An_image_is_a_415_unsupported_type()
    {
        using var owner = await SignInAsync(ApiFactory.OwnerEmail);
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];

        using var response = await owner.UploadAsync("captura.png", png, "image/png", Ct);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorBody>(Ct);
        Assert.Equal("unsupported_file_type", error?.Code);
        var page = await owner.Http.GetFromJsonAsync<PageOf<DocumentSummary>>("/api/v1/documents", Ct);
        Assert.Equal(0, page?.Total);
    }

    [Fact]
    public async Task A_deleted_document_leaves_the_list()
    {
        using var owner = await SignInAsync(ApiFactory.OwnerEmail);
        var document = await owner.UploadCorpusFileAsync(Corpus, Ct);

        using var response = await owner.Http.DeleteAsync(new Uri($"/api/v1/documents/{document.Id}", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var page = await owner.Http.GetFromJsonAsync<PageOf<DocumentSummary>>("/api/v1/documents", Ct);
        Assert.Equal(0, page?.Total);
    }
}
