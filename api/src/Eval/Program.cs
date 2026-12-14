using Asistente.Api.Ai;
using Asistente.Api.Ai.Citations;
using Asistente.Api.Data;
using Asistente.Api.Search;
using Asistente.Api.Usage;
using Asistente.Eval;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

// Evaluation runner: runs eval/questions.json through the API services in process and stores an evaluation run.
// Configuration is the API's: appsettings(.{environment}).json, the same user-secrets and environment variables.

const string UserSecretsId = "asistente-documental-ia-api";

var root = EvalOptions.FindRepositoryRoot();
var (options, error) = EvalOptions.Parse(args, root);
if (options is null)
{
    Console.Error.WriteLine(string.IsNullOrEmpty(error) ? EvalOptions.Usage : error + Environment.NewLine + EvalOptions.Usage);
    return string.IsNullOrEmpty(error) ? 0 : (int)RunEnd.Error;
}

var environment = options.Environment
    ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
    ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
    ?? "Development";
var apiFolder = Path.Combine(root, "api", "src", "Api");
var builder = new ConfigurationBuilder()
    .AddJsonFile(Path.Combine(apiFolder, "appsettings.json"), optional: true)
    .AddJsonFile(Path.Combine(apiFolder, $"appsettings.{environment}.json"), optional: true);
if (string.Equals(environment, "Development", StringComparison.OrdinalIgnoreCase))
{
    builder.AddUserSecrets(UserSecretsId);
}
builder.AddEnvironmentVariables();
var overrides = new Dictionary<string, string?>
{
    // Each question is graded alone: no previous turns travel with it, and the fake model does not pause.
    ["Ai:HistoryTurns"] = "0",
    ["Ai:FakeDelayMs"] = "0",
};
if (options.Provider is not null)
{
    overrides["Ai:Provider"] = options.Provider;
}
IConfiguration configuration = builder.AddInMemoryCollection(overrides).Build();

var services = new ServiceCollection();
services.AddLogging(l => l.AddSimpleConsole(o => o.SingleLine = true).SetMinimumLevel(LogLevel.Warning));
services.AddSingleton(configuration);
services.AddSingleton(TimeProvider.System);
services.AddDbContext<AppDbContext>(o => o.UseSqlServer(configuration.GetConnectionString("Default")));
services.AddSearch(configuration);
services.AddAnswerModel(configuration);
services.AddUsage(configuration);
services.AddAiSafety();

using var cancel = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancel.Cancel();
};

await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
try
{
    return await new EvaluationRunner(provider, options, Console.Out).RunAsync(cancel.Token).ConfigureAwait(false);
}
catch (EvalException ex)
{
    Console.Error.WriteLine(ex.Message);
    return (int)RunEnd.Error;
}
