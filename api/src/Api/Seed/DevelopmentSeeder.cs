using System.Security.Cryptography;
using Asistente.Api.Data;
using Asistente.Api.Data.Entities;
using Asistente.Api.UseCases;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Asistente.Api.Seed;

/// <summary>
/// Development data: fictitious users and, with <c>Seed:Corpus</c>, the fictitious documents of <c>corpus/</c>.
/// No password lives in the repository: it comes from <c>Seed:Password</c> (user-secrets or <c>Seed__Password</c>);
/// if missing, a random one is generated and printed once. In Development a configured password also resets the
/// demo accounts to it, so a lost random password is not a dead end.
/// </summary>
public static partial class DevelopmentSeeder
{
    public const string CorpusFolderName = "corpus";
    public const string OwnerEmail = "owner@example.com";

    /// <summary>Files of the corpus folder that describe it instead of being documents.</summary>
    private static readonly string[] NotDocuments = ["INDEX.md", "README.md"];

    private static readonly string[] Extensions = [".md", ".markdown", ".txt", ".pdf"];

    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        using var scope = services.CreateScope();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var environment = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Seed");

        var password = config["Seed:Password"];
        var generated = string.IsNullOrWhiteSpace(password);
        if (generated)
        {
            password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(12));
        }
        if (await SeedUsersAsync(scope.ServiceProvider, password!, ct).ConfigureAwait(false))
        {
            if (generated)
            {
                LogGeneratedPassword(logger, password!);
            }
        }
        else if (!generated && environment.IsDevelopment())
        {
            // A random password is printed only once; a configured one brings the demo accounts back to it.
            await ResetDemoPasswordsAsync(scope.ServiceProvider, password!, ct).ConfigureAwait(false);
        }

        // The corpus is demo data for a developer's own database: never loaded in any other environment.
        if (environment.IsDevelopment() && config.GetValue("Seed:Corpus", false))
        {
            var folder = ResolveCorpusPath(config["Seed:CorpusPath"], environment.ContentRootPath);
            await SeedCorpusAsync(scope.ServiceProvider, folder, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Sets the demo accounts' password to <paramref name="password"/> where it differs.</summary>
    public static async Task ResetDemoPasswordsAsync(IServiceProvider services, string password, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrEmpty(password);
        var db = services.GetRequiredService<AppDbContext>();
        var hasher = services.GetRequiredService<IPasswordHasher<User>>();
        string[] demo = [OwnerEmail, "staff@example.com", "staff2@example.com"];
        var users = await db.Users.Where(u => demo.Contains(u.Email)).ToListAsync(ct).ConfigureAwait(false);
        foreach (var user in users.Where(u => hasher.VerifyHashedPassword(u, u.PasswordHash, password) == PasswordVerificationResult.Failed))
        {
            user.PasswordHash = hasher.HashPassword(user, password);
        }
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Creates the three demo users when the database has none. Returns whether it created them.</summary>
    public static async Task<bool> SeedUsersAsync(IServiceProvider services, string password, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrEmpty(password);
        var db = services.GetRequiredService<AppDbContext>();
        var hasher = services.GetRequiredService<IPasswordHasher<User>>();
        if (await db.Users.AnyAsync(ct).ConfigureAwait(false))
        {
            return false;
        }

        var now = DateTime.UtcNow;
        User[] users =
        [
            new() { Name = "Ana Ruiz", Email = OwnerEmail, Role = Roles.Owner, CreatedAt = now },
            new() { Name = "Martín Sosa", Email = "staff@example.com", Role = Roles.Staff, CreatedAt = now },
            new() { Name = "Lucía Paz", Email = "staff2@example.com", Role = Roles.Staff, CreatedAt = now },
        ];
        foreach (var user in users)
        {
            user.PasswordHash = hasher.HashPassword(user, password);
        }
        db.Users.AddRange(users);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Loads, through the ingest use case and inline, every corpus file whose SHA-256 is not stored yet. A file the
    /// owner deleted is not loaded again; one that failed is retried. A missing folder is logged and skipped.
    /// </summary>
    public static async Task SeedCorpusAsync(IServiceProvider services, string? folder, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        var db = services.GetRequiredService<AppDbContext>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("Seed");
        if (folder is null || !Directory.Exists(folder))
        {
            LogCorpusMissing(logger, folder ?? CorpusFolderName);
            return;
        }

        var ownerId = await db.Users.AsNoTracking()
            .Where(u => u.Role == Roles.Owner)
            .OrderBy(u => u.Email == OwnerEmail ? 0 : 1).ThenBy(u => u.Id)
            .Select(u => (int?)u.Id)
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);
        if (ownerId is null)
        {
            LogNoOwner(logger);
            return;
        }

        var ingest = services.GetRequiredService<IngestDocument>();
        int loaded = 0, present = 0, failed = 0;
        foreach (var file in CorpusFiles(folder))
        {
            var content = await File.ReadAllBytesAsync(file, ct).ConfigureAwait(false);
            var sha = Convert.ToHexStringLower(SHA256.HashData(content));
            // Ignoring the query filter keeps a document the owner deleted from coming back on every start.
            var known = await db.Documents.IgnoreQueryFilters().AsNoTracking()
                .AnyAsync(d => d.Sha256 == sha && (d.Status != DocumentStatus.Failed || d.DeletedAt != null), ct)
                .ConfigureAwait(false);
            if (known)
            {
                present++;
                continue;
            }

            var name = Path.GetFileName(file);
            var outcome = await ingest.IngestNowAsync(new IngestUpload(name, null, null, content, ownerId.Value), ct).ConfigureAwait(false);
            if (outcome.Document is { Status: DocumentStatus.Ready } document)
            {
                loaded++;
                LogDocumentLoaded(logger, name, document.Id, document.ChunkCount);
            }
            else
            {
                failed++;
                LogDocumentNotLoaded(logger, name, outcome.ErrorCode ?? outcome.Document?.FailureReason ?? "unknown");
            }
        }
        LogCorpusDone(logger, loaded, present, failed);
    }

    /// <summary>
    /// <paramref name="configured"/> (absolute, or relative to the content root) when given; otherwise the first
    /// <c>corpus</c> folder found walking up from the content root. Null when there is none.
    /// </summary>
    public static string? ResolveCorpusPath(string? configured, string contentRoot)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return Path.GetFullPath(configured, contentRoot);
        }
        for (var dir = new DirectoryInfo(contentRoot); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, CorpusFolderName);
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }
        return null;
    }

    private static IEnumerable<string> CorpusFiles(string folder) => Directory.GetFiles(folder)
        .Where(f => Extensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
        .Where(f => !NotDocuments.Contains(Path.GetFileName(f), StringComparer.OrdinalIgnoreCase))
        .Order(StringComparer.Ordinal);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Demo users created (owner@example.com, staff@example.com, staff2@example.com). Generated password, shown once: {Password}")]
    private static partial void LogGeneratedPassword(ILogger logger, string password);

    [LoggerMessage(Level = LogLevel.Information, Message = "Corpus folder not found ({Folder}); no documents loaded.")]
    private static partial void LogCorpusMissing(ILogger logger, string folder);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No owner user to upload the corpus; no documents loaded.")]
    private static partial void LogNoOwner(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Corpus: {FileName} loaded as document {DocumentId} ({Chunks} chunks).")]
    private static partial void LogDocumentLoaded(ILogger logger, string fileName, int documentId, int chunks);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Corpus: {FileName} not loaded ({Reason}).")]
    private static partial void LogDocumentNotLoaded(ILogger logger, string fileName, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Corpus: {Loaded} loaded, {Present} already present, {Failed} not loaded.")]
    private static partial void LogCorpusDone(ILogger logger, int loaded, int present, int failed);
}
