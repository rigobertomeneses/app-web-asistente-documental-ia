using System.Security.Cryptography;
using Asistente.Api.Ai;
using Asistente.Api.Ai.Fake;
using Asistente.Api.Contracts;
using Asistente.Api.Data;
using Asistente.Api.Seed;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Asistente.Api.Tests.Infrastructure;

/// <summary>
/// The whole API in memory against a real SQL Server test database. Environment <c>Testing</c>, fake provider, random
/// JWT signing key, no seeding on start. The database name passes <see cref="TestDatabaseGuard"/> before anything
/// connects; the fixture then migrates it and each test empties it with <see cref="ResetAsync"/>.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string OwnerEmail = DevelopmentSeeder.OwnerEmail;
    public const string StaffEmail = "staff@example.com";
    public const string OtherStaffEmail = "staff2@example.com";

    /// <summary>Checked here, in the constructor: a bad name stops the run before a host or a connection exists.</summary>
    public string ConnectionString { get; } = TestDatabaseGuard.ConnectionString();

    /// <summary>Password of the demo users in this run; random, never stored.</summary>
    public string Password { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));

    private Dictionary<string, string?> Settings => new()
    {
        ["ConnectionStrings:Default"] = ConnectionString,
        ["Jwt:SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)),
        ["Ai:Provider"] = AiOptions.FakeProvider,
        ["Ai:FakeDelayMs"] = "0",
        ["Seed:Enabled"] = "false",
        ["Seed:Corpus"] = "false",
        ["Seed:Password"] = Password,
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var settings = Settings;
        builder.UseEnvironment("Testing");
        foreach (var (key, value) in settings)
        {
            builder.UseSetting(key, value);
        }
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(settings));
        builder.ConfigureTestServices(services =>
        {
            // Whatever the environment says, the context uses the connection string the guard checked.
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.AddDbContext<AppDbContext>(o => o.UseSqlServer(ConnectionString));

            // Tests never call a paid model, even if the machine sets Ai__Provider.
            services.RemoveAll<IAnswerModel>();
            services.AddSingleton<IAnswerModel, FakeAnswerModel>();
        });
    }

    public async ValueTask InitializeAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        EnsureGuarded(db);
        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Empties every table (children first) and creates the demo users again.</summary>
    public async Task ResetAsync(CancellationToken ct)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        EnsureGuarded(db);

        await db.Citations.IgnoreQueryFilters().ExecuteDeleteAsync(ct);
        await db.UsageRecords.IgnoreQueryFilters().ExecuteDeleteAsync(ct);
        await db.Messages.IgnoreQueryFilters().ExecuteDeleteAsync(ct);
        await db.Conversations.IgnoreQueryFilters().ExecuteDeleteAsync(ct);
        await db.EvaluationResults.IgnoreQueryFilters().ExecuteDeleteAsync(ct);
        await db.EvaluationRuns.IgnoreQueryFilters().ExecuteDeleteAsync(ct);
        await db.ChunkTerms.IgnoreQueryFilters().ExecuteDeleteAsync(ct);
        await db.Chunks.IgnoreQueryFilters().ExecuteDeleteAsync(ct);
        await db.Terms.IgnoreQueryFilters().ExecuteDeleteAsync(ct);
        await db.Documents.IgnoreQueryFilters().ExecuteDeleteAsync(ct);
        await db.Users.IgnoreQueryFilters().ExecuteDeleteAsync(ct);

        await DevelopmentSeeder.SeedUsersAsync(scope.ServiceProvider, Password, ct);
    }

    /// <summary>Runs <paramref name="work"/> with a scoped service provider of the API under test.</summary>
    public async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        await using var scope = Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }

    /// <summary>Second check, on the connection the context really uses, before it is opened.</summary>
    private static void EnsureGuarded(AppDbContext db) =>
        TestDatabaseGuard.EnsureAllowed(db.Database.GetConnectionString() ?? "");
}
