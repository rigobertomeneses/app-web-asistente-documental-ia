using System.Globalization;
using Asistente.Api.Contracts;

namespace Asistente.Api.Usage;

/// <summary>US dollars per million tokens for one model. Cache reads and cache writes are priced apart from input.</summary>
public sealed class ModelPrice
{
    public decimal Input { get; set; }

    public decimal Output { get; set; }

    public decimal CacheRead { get; set; }

    /// <summary>Price of a 5-minute cache write (the only TTL the answer model uses).</summary>
    public decimal CacheWrite { get; set; }

    public ModelPrice Copy() => new() { Input = Input, Output = Output, CacheRead = CacheRead, CacheWrite = CacheWrite };
}

/// <summary>
/// Prices per model (ADR 0005): defaults in code for the default model, overridden or extended from configuration
/// (<c>Pricing:&lt;model&gt;:Input|Output|CacheRead|CacheWrite</c>, e.g. <c>Pricing__claude-opus-5-5__Input</c>).
/// The fake provider costs nothing. A model with no price costs 0 and the recorder logs a warning: no price is guessed.
/// </summary>
public sealed class PriceTable
{
    public const string SectionName = "Pricing";
    public const string FakeProvider = "fake";
    public const int CostDecimals = 6;

    private const decimal TokensPerUnit = 1_000_000m;

    /// <summary>
    /// Published first-party API prices for the default model (Anthropic pricing page). A 5-minute cache write is
    /// 1.25 × input; a cache read is 0.20 per million on this model.
    /// </summary>
    public static IReadOnlyDictionary<string, ModelPrice> Defaults { get; } = new Dictionary<string, ModelPrice>(StringComparer.OrdinalIgnoreCase)
    {
        ["claude-opus-5-5"] = new() { Input = 4m, Output = 20m, CacheRead = 0.20m, CacheWrite = 5m },
    };

    private readonly Dictionary<string, ModelPrice> prices;

    public PriceTable(IReadOnlyDictionary<string, ModelPrice> prices)
    {
        ArgumentNullException.ThrowIfNull(prices);
        this.prices = new Dictionary<string, ModelPrice>(StringComparer.OrdinalIgnoreCase);
        foreach (var (model, price) in prices)
        {
            if (price.Input < 0 || price.Output < 0 || price.CacheRead < 0 || price.CacheWrite < 0)
            {
                throw new InvalidOperationException(string.Format(
                    CultureInfo.InvariantCulture, "Pricing:{0} has a negative price.", model));
            }
            this.prices[model] = price.Copy();
        }
    }

    /// <summary>The defaults, with each <c>Pricing:&lt;model&gt;</c> section applied on top (field by field).</summary>
    public static PriceTable FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var merged = Defaults.ToDictionary(p => p.Key, p => p.Value.Copy(), StringComparer.OrdinalIgnoreCase);
        foreach (var section in configuration.GetSection(SectionName).GetChildren())
        {
            if (!merged.TryGetValue(section.Key, out var price))
            {
                price = new ModelPrice();
                merged[section.Key] = price;
            }
            section.Bind(price);
        }
        return new PriceTable(merged);
    }

    public IReadOnlyCollection<string> Models => prices.Keys;

    /// <summary>The price of a model, or null when the table has none.</summary>
    public ModelPrice? Find(string model) => prices.TryGetValue(model, out var price) ? price.Copy() : null;

    /// <summary>
    /// Cost of one answer in US dollars, rounded to 6 decimals. Returns <c>null</c> when the model has no price
    /// (the caller records 0 and warns); the fake provider is always 0.
    /// </summary>
    public decimal? Cost(string provider, string model, TokenUsage tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        if (string.Equals(provider, FakeProvider, StringComparison.OrdinalIgnoreCase))
        {
            return 0m;
        }
        return prices.TryGetValue(model, out var price) ? Cost(price, tokens) : null;
    }

    public static decimal Cost(ModelPrice price, TokenUsage tokens)
    {
        ArgumentNullException.ThrowIfNull(price);
        ArgumentNullException.ThrowIfNull(tokens);
        var total =
            (tokens.InputTokens * price.Input)
            + (tokens.OutputTokens * price.Output)
            + (tokens.CacheReadTokens * price.CacheRead)
            + (tokens.CacheWriteTokens * price.CacheWrite);
        return Math.Round(total / TokensPerUnit, CostDecimals, MidpointRounding.AwayFromZero);
    }
}
