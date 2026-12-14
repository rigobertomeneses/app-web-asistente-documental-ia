using System.Security.Cryptography;
using Asistente.Api.Data;
using Asistente.Api.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Asistente.Api.Seed;

/// <summary>
/// Development data: fictitious users only (T13 adds the corpus). No password lives in the repository: it comes from
/// <c>Seed:Password</c> (user-secrets or <c>Seed__Password</c>); if missing, a random one is generated and printed once.
/// </summary>
public static partial class DevelopmentSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Seed");

        if (await db.Users.AnyAsync(ct).ConfigureAwait(false))
        {
            return;
        }

        var password = config["Seed:Password"];
        var generated = string.IsNullOrWhiteSpace(password);
        if (generated)
        {
            password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(12));
        }

        var now = DateTime.UtcNow;
        User[] users =
        [
            new() { Name = "Ana Ruiz", Email = "owner@example.com", Role = Roles.Owner, CreatedAt = now },
            new() { Name = "Martín Sosa", Email = "staff@example.com", Role = Roles.Staff, CreatedAt = now },
            new() { Name = "Lucía Paz", Email = "staff2@example.com", Role = Roles.Staff, CreatedAt = now },
        ];
        foreach (var user in users)
        {
            user.PasswordHash = hasher.HashPassword(user, password!);
        }
        db.Users.AddRange(users);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);

        if (generated)
        {
            LogGeneratedPassword(logger, password!);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Demo users created (owner@example.com, staff@example.com, staff2@example.com). Generated password, shown once: {Password}")]
    private static partial void LogGeneratedPassword(ILogger logger, string password);
}
