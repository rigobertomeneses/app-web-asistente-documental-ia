using System.Net.Http.Json;
using Asistente.Api.Data;
using Asistente.Api.Documents;
using Asistente.Api.Seed;
using Asistente.Api.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Asistente.Api.Tests.Integration;

/// <summary>The corpus loader, called on purpose: in Testing nothing is seeded on start.</summary>
public sealed class SeedTests(ApiFactory api) : DatabaseTest(api)
{
    [Fact]
    public async Task Nothing_is_seeded_on_start_outside_development()
    {
        var documents = await Api.WithScopeAsync(s => s.GetRequiredService<AppDbContext>().Documents.CountAsync(Ct));

        Assert.Equal(0, documents);
    }

    [Fact]
    public async Task The_corpus_loads_every_document_once()
    {
        var folder = ApiClient.CorpusFolder();
        var expected = Directory.GetFiles(folder, "*.md")
            .Count(f => !string.Equals(Path.GetFileName(f), "INDEX.md", StringComparison.OrdinalIgnoreCase));

        await Api.WithScopeAsync(async s => { await DevelopmentSeeder.SeedCorpusAsync(s, folder, Ct); return 0; });
        await Api.WithScopeAsync(async s => { await DevelopmentSeeder.SeedCorpusAsync(s, folder, Ct); return 0; });

        using var owner = await SignInAsync(ApiFactory.OwnerEmail);
        var page = await owner.Http.GetFromJsonAsync<PageOf<DocumentSummary>>("/api/v1/documents?pageSize=100", Ct);
        Assert.NotNull(page);
        Assert.Equal(expected, page.Total);
        Assert.All(page.Items, d => Assert.Equal("ready", d.Status));
        Assert.Equal(expected, page.Items.Select(d => d.FileName).Distinct().Count());
    }

    [Fact]
    public async Task A_missing_corpus_folder_is_skipped()
    {
        var missing = Path.Combine(Path.GetTempPath(), "corpus-that-does-not-exist-" + Guid.NewGuid().ToString("N"));

        await Api.WithScopeAsync(async s => { await DevelopmentSeeder.SeedCorpusAsync(s, missing, Ct); return 0; });

        var documents = await Api.WithScopeAsync(s => s.GetRequiredService<AppDbContext>().Documents.CountAsync(Ct));
        Assert.Equal(0, documents);
    }
}
