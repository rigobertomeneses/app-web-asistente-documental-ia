# 0005. Model choice, cost from configured prices, and a cached system prompt

- Status: accepted (design; real cost not measured yet)
- Date: 2026-12-14

## Context

With the Claude provider every question costs money, and a portfolio project that shows AI in a product should show
what each answer costs and how long it took. Which model to use is a trade-off between quality and cost that the
person paying for the key decides. Prices change over time and must not require a code change or a migration.

## Decision

- Default model **`claude-opus-5-5`**, set with **`Ai__Model`**. Moving to a cheaper model is a configuration change
  that the owner of the key decides after seeing real costs.
- The request enables the **server-side fallback the API offers when a request is refused**, instead of retrying
  with another model in our code. If the answer still fails, the stream ends with `error` / `model_unavailable`
  ([api](../api.md#error-codes)).
- **Prices live in configuration** (`Ai__Pricing`, per model: input, output and cache tokens per million). Cost =
  usage reported by the API × that table, stored in `usage_records.cost_usd` with six decimals. The repository ships
  no price values it has not checked: the table is filled from the provider's published prices when the key is
  configured.
- The **system prompt is cached** (prompt caching on the instructions block), since it is identical for every
  question. The document fragments change per question and are not cached.
- Every answer records input, output, cache-read and cache-write tokens (priced apart), latency, model and provider
  ([database](../database.md#tables)); the owner sees totals per day.

## Consequences

- The cost panel reads stored figures; changing prices affects new records only, which is the honest behaviour.
- The fake provider records cost `0`, so the panel works without a key but shows no real money.
- **Not measured yet:** the real cost per question, the latency, and how much the cache saves. A system prompt may be
  shorter than the minimum the API caches, in which case caching does nothing; that is checked with the first real
  calls. All of it is measured in the evaluation run (`api/src/Eval`).
- **It does not guarantee** an exact bill: the stored cost is an estimate from configured prices, not the invoice.

## Alternatives considered

- **A cheaper model by default:** lower cost, but the choice belongs to whoever pays, after seeing numbers.
- **Prices hard-coded in C#:** a release for every price change, and stale values in an old clone.
- **Retrying refusals with another model in our code:** more moving parts than the fallback the server already offers.
- **Caching the fragments too:** they change with every question, so the cache would rarely hit.
