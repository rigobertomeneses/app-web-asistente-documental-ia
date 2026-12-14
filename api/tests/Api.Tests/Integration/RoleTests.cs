using System.Net;
using System.Net.Http.Json;
using Asistente.Api.Errors;
using Asistente.Api.Tests.Infrastructure;

namespace Asistente.Api.Tests.Integration;

/// <summary>Owner-only routes refuse staff with 403 <c>forbidden</c>, and leave nothing changed.</summary>
public sealed class RoleTests(ApiFactory api) : DatabaseTest(api)
{
    [Fact]
    public async Task Staff_cannot_upload_a_document()
    {
        using var staff = await SignInAsync(ApiFactory.StaffEmail);

        using var response = await staff.UploadAsync(
            "02-politica-de-honorarios.md", ApiClient.CorpusFile("02-politica-de-honorarios.md"), "text/markdown", Ct);

        await AssertForbiddenAsync(response);
        using var owner = await SignInAsync(ApiFactory.OwnerEmail);
        var page = await owner.Http.GetFromJsonAsync<Documents.PageOf<Documents.DocumentSummary>>("/api/v1/documents", Ct);
        Assert.Equal(0, page?.Total);
    }

    [Fact]
    public async Task Staff_cannot_delete_a_document()
    {
        using var owner = await SignInAsync(ApiFactory.OwnerEmail);
        var document = await owner.UploadCorpusFileAsync("02-politica-de-honorarios.md", Ct);
        using var staff = await SignInAsync(ApiFactory.StaffEmail);

        using var response = await staff.Http.DeleteAsync(new Uri($"/api/v1/documents/{document.Id}", UriKind.Relative), Ct);

        await AssertForbiddenAsync(response);
        using var still = await owner.Http.GetAsync(new Uri($"/api/v1/documents/{document.Id}", UriKind.Relative), Ct);
        Assert.Equal(HttpStatusCode.OK, still.StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/usage/summary")]
    [InlineData("/api/v1/usage/requests")]
    [InlineData("/api/v1/evaluation/runs")]
    public async Task Staff_cannot_see_usage_or_evaluation(string path)
    {
        using var staff = await SignInAsync(ApiFactory.StaffEmail);

        using var response = await staff.Http.GetAsync(new Uri(path, UriKind.Relative), Ct);

        await AssertForbiddenAsync(response);
    }

    [Fact]
    public async Task The_owner_sees_the_usage_summary()
    {
        using var owner = await SignInAsync(ApiFactory.OwnerEmail);

        using var response = await owner.Http.GetAsync(new Uri("/api/v1/usage/summary", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task AssertForbiddenAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorBody>(Ct);
        Assert.Equal("forbidden", error?.Code);
    }
}
