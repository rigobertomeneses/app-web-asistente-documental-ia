using Asistente.Api.Contracts;
using Asistente.Api.Usage;
using Microsoft.Extensions.Configuration;

namespace Asistente.Api.Tests.Usage;

/// <summary>Cost = tokens × price per million, cache reads and writes apart, rounded to 6 decimals (ADR 0005).</summary>
public class PriceTableTests
{
    private const string DefaultModel = "claude-opus-5-5";

    [Fact]
    public void Default_model_prices_input_and_output_per_million()
    {
        var table = PriceTable.FromConfiguration(new ConfigurationBuilder().Build());

        var cost = table.Cost("claude", DefaultModel, new TokenUsage(1_000_000, 1_000_000, 0, 0));

        Assert.Equal(24m, cost);
    }

    [Fact]
    public void Cache_reads_and_writes_are_priced_apart()
    {
        var table = PriceTable.FromConfiguration(new ConfigurationBuilder().Build());

        // 2 000 input × 4 + 500 output × 20 + 10 000 cache read × 0.20 + 3 000 cache write × 5, per million.
        var cost = table.Cost("claude", DefaultModel, new TokenUsage(2_000, 500, 10_000, 3_000));

        Assert.Equal(0.035m, cost);
    }

    [Fact]
    public void Cache_write_default_is_one_and_a_quarter_times_input()
    {
        var price = PriceTable.Defaults[DefaultModel];

        Assert.Equal(price.Input * 1.25m, price.CacheWrite);
    }

    [Fact]
    public void Cost_is_rounded_to_six_decimals()
    {
        var cost = PriceTable.Cost(new ModelPrice { Input = 4m }, new TokenUsage(1, 0, 0, 0));

        Assert.Equal(0.000004m, cost);
        Assert.Equal(0.000001m, PriceTable.Cost(new ModelPrice { CacheRead = 0.75m }, new TokenUsage(0, 0, 1, 0)));
    }

    [Fact]
    public void Fake_provider_costs_nothing_whatever_the_model()
    {
        var table = PriceTable.FromConfiguration(new ConfigurationBuilder().Build());

        Assert.Equal(0m, table.Cost("fake", "fake-model", new TokenUsage(5_000, 5_000, 0, 0)));
        Assert.Equal(0m, table.Cost("fake", DefaultModel, new TokenUsage(5_000, 5_000, 0, 0)));
    }

    [Fact]
    public void Unknown_model_has_no_price()
    {
        var table = PriceTable.FromConfiguration(new ConfigurationBuilder().Build());

        Assert.Null(table.Cost("claude", "some-other-model", new TokenUsage(1_000, 1_000, 0, 0)));
    }

    [Fact]
    public void Configuration_overrides_a_default_field_by_field_and_adds_models()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Pricing:claude-opus-5-5:Output"] = "30",
                ["Pricing:another-model:Input"] = "1",
                ["Pricing:another-model:Output"] = "2",
            })
            .Build();

        var table = PriceTable.FromConfiguration(configuration);

        var opus = table.Find(DefaultModel)!;
        Assert.Equal(4m, opus.Input);
        Assert.Equal(30m, opus.Output);
        Assert.Equal(3m, table.Cost("claude", "another-model", new TokenUsage(1_000_000, 1_000_000, 0, 0)));
    }

    [Fact]
    public void Negative_price_is_rejected()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Pricing:bad-model:Input"] = "-1" })
            .Build();

        Assert.Throws<InvalidOperationException>(() => PriceTable.FromConfiguration(configuration));
    }
}
