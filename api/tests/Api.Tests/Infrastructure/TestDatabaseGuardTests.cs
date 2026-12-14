namespace Asistente.Api.Tests.Infrastructure;

/// <summary>The guard is pure string checking: these tests never open a connection.</summary>
public sealed class TestDatabaseGuardTests
{
    [Theory]
    [InlineData("asistente_documental", false)]
    [InlineData("ASISTENTE_DOCUMENTAL", false)]
    [InlineData("otra_base", false)]
    [InlineData("master", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("asistente_documental_test", true)]
    public void Only_prefixed_databases_other_than_the_development_one_are_allowed(string? database, bool allowed) =>
        Assert.Equal(allowed, TestDatabaseGuard.IsAllowed(database));

    [Theory]
    [InlineData("asistente_documental")]
    [InlineData("otra_base")]
    public void A_rejected_name_stops_with_a_clear_message(string database)
    {
        var connectionString = $"Server=localhost;Database={database};Trusted_Connection=True;TrustServerCertificate=True";

        var error = Assert.Throws<InvalidOperationException>(() => TestDatabaseGuard.EnsureAllowed(connectionString));

        Assert.Contains(database, error.Message, StringComparison.Ordinal);
        Assert.Contains(TestDatabaseGuard.EnvironmentVariable, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_test_database_is_accepted_and_returned()
    {
        var connectionString = "Server=localhost;Database=asistente_documental_test;Trusted_Connection=True;TrustServerCertificate=True";

        Assert.Equal("asistente_documental_test", TestDatabaseGuard.EnsureAllowed(connectionString));
    }

    [Fact]
    public void A_connection_string_without_a_database_is_rejected() =>
        Assert.Throws<InvalidOperationException>(() =>
            TestDatabaseGuard.EnsureAllowed("Server=localhost;Trusted_Connection=True;TrustServerCertificate=True"));

    [Fact]
    public void The_default_points_at_the_test_database() =>
        Assert.Equal("asistente_documental_test", TestDatabaseGuard.EnsureAllowed(TestDatabaseGuard.DefaultConnectionString));
}
