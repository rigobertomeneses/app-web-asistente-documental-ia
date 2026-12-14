using Microsoft.Data.SqlClient;

namespace Asistente.Api.Tests.Infrastructure;

/// <summary>
/// The tests create, migrate and empty a database. The SQL Server they point at may host other projects' databases and
/// this project's development database, so the name is checked before any connection is opened: it must start with
/// <see cref="Prefix"/> and must not be <see cref="DevelopmentDatabase"/> itself.
/// </summary>
public static class TestDatabaseGuard
{
    public const string Prefix = "asistente_documental";
    public const string DevelopmentDatabase = "asistente_documental";
    public const string EnvironmentVariable = "ASISTENTE_TEST_DB";
    public const string DefaultConnectionString =
        "Server=localhost;Database=asistente_documental_test;Trusted_Connection=True;TrustServerCertificate=True";

    /// <summary>The connection string from <see cref="EnvironmentVariable"/>, or the default, already checked.</summary>
    public static string ConnectionString()
    {
        var value = Environment.GetEnvironmentVariable(EnvironmentVariable);
        var connectionString = string.IsNullOrWhiteSpace(value) ? DefaultConnectionString : value;
        EnsureAllowed(connectionString);
        return connectionString;
    }

    /// <summary>Throws when the database named in the connection string is not one the tests may wipe.</summary>
    public static string EnsureAllowed(string connectionString)
    {
        ArgumentNullException.ThrowIfNull(connectionString);
        string database;
        try
        {
            database = new SqlConnectionStringBuilder(connectionString).InitialCatalog;
        }
        catch (ArgumentException ex)
        {
            throw new InvalidOperationException($"{EnvironmentVariable} is not a valid SQL Server connection string.", ex);
        }
        var reason = RejectionReason(database);
        return reason is null
            ? database
            : throw new InvalidOperationException(
                $"Refusing to use database '{database}' for tests: {reason} Set {EnvironmentVariable} to a database such as {Prefix}_test.");
    }

    /// <summary>Null when <paramref name="database"/> is allowed; otherwise why not. Never touches a server.</summary>
    public static string? RejectionReason(string? database)
    {
        if (string.IsNullOrWhiteSpace(database))
        {
            return "the connection string names no database.";
        }
        var name = database.Trim();
        if (string.Equals(name, DevelopmentDatabase, StringComparison.OrdinalIgnoreCase))
        {
            return "it is the development database.";
        }
        if (!name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            return $"its name does not start with '{Prefix}'.";
        }
        return null;
    }

    public static bool IsAllowed(string? database) => RejectionReason(database) is null;
}
