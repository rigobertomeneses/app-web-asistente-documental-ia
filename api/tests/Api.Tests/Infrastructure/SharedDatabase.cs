namespace Asistente.Api.Tests.Infrastructure;

/// <summary>
/// Every test class that uses the test database joins this collection: one <see cref="ApiFactory"/> for all of them,
/// and xUnit runs the classes of a collection one after the other, never in parallel.
/// </summary>
[CollectionDefinition(Name)]
public sealed class SharedDatabase : ICollectionFixture<ApiFactory>
{
    public const string Name = "database";
}

/// <summary>Base of the integration tests: an empty database with the demo users before each test.</summary>
[Collection(SharedDatabase.Name)]
public abstract class DatabaseTest(ApiFactory api) : IAsyncLifetime
{
    protected ApiFactory Api { get; } = api;

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    public virtual async ValueTask InitializeAsync() => await Api.ResetAsync(Ct);

    public virtual ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    /// <summary>A client signed in as <paramref name="email"/>.</summary>
    protected Task<ApiClient> SignInAsync(string email) => ApiClient.SignInAsync(Api, email, Ct);

    /// <summary>A client with no token.</summary>
    protected ApiClient Anonymous() => new(Api.CreateClient(), user: null);
}
