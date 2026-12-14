using System.Globalization;

namespace Asistente.Eval;

/// <summary>Command-line options. Paths default to <c>eval/questions.json</c> and <c>corpus/</c> under the repository root.</summary>
internal sealed record EvalOptions(
    string QuestionsPath,
    string CorpusPath,
    string? Provider,
    int? Limit,
    decimal MaxCostUsd,
    string? Environment)
{
    public const decimal DefaultMaxCostUsd = 5m;

    public const string Usage = """
        Usage: dotnet run --project src/Eval -- [options]

          --provider fake|claude   Answer model (default: Ai:Provider from configuration).
          --limit N                Run only the first N questions.
          --max-cost-usd D         Stop before the next question once the run cost reaches D (default 5).
          --questions PATH         Question set (default: eval/questions.json at the repository root).
          --corpus PATH            Folder with the documents to load if missing (default: corpus/ at the repository root).
          --environment NAME       Configuration environment (default: DOTNET_ENVIRONMENT, else Development).
          --help                   Show this help.

        Exit codes: 0 finished, 1 error, 2 stopped at the cost cap, 3 cancelled.
        """;

    /// <summary>Parses the arguments; returns an error message instead of throwing.</summary>
    public static (EvalOptions? Options, string? Error) Parse(IReadOnlyList<string> args, string repositoryRoot)
    {
        string? questions = null, corpus = null, provider = null, environment = null;
        int? limit = null;
        var maxCost = DefaultMaxCostUsd;
        for (var i = 0; i < args.Count; i++)
        {
            var name = args[i];
            if (name is "--help" or "-h")
            {
                return (null, "");
            }
            if (i + 1 >= args.Count)
            {
                return (null, $"Missing value for {name}.");
            }
            var value = args[++i];
            switch (name)
            {
                case "--questions":
                    questions = value;
                    break;
                case "--corpus":
                    corpus = value;
                    break;
                case "--environment":
                    environment = value;
                    break;
                case "--provider":
                    provider = value.Trim().ToLowerInvariant();
                    if (provider is not ("fake" or "claude"))
                    {
                        return (null, "--provider must be fake or claude.");
                    }
                    break;
                case "--limit":
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n < 1)
                    {
                        return (null, "--limit must be a whole number of at least 1.");
                    }
                    limit = n;
                    break;
                case "--max-cost-usd":
                    if (!decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var d) || d < 0)
                    {
                        return (null, "--max-cost-usd must be a number of 0 or more (use a dot for decimals).");
                    }
                    maxCost = d;
                    break;
                default:
                    return (null, $"Unknown option {name}.");
            }
        }
        return (new EvalOptions(
            Path.GetFullPath(questions ?? Path.Combine(repositoryRoot, "eval", "questions.json")),
            Path.GetFullPath(corpus ?? Path.Combine(repositoryRoot, "corpus")),
            provider,
            limit,
            maxCost,
            environment), null);
    }

    /// <summary>The first folder, from the working directory and then from the binary up, that holds <c>eval/questions.json</c>.</summary>
    public static string FindRepositoryRoot()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "eval", "questions.json")))
                {
                    return dir.FullName;
                }
            }
        }
        return Directory.GetCurrentDirectory();
    }
}
