# 0005. Model choice, cost from configured prices, and a cached system prompt

- Status: accepted (real cost measured in the evaluation: about US$ 0.01 per answer)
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
- **Prices are a table in code that configuration overrides** (`Pricing:<model>:Input|Output|CacheRead|CacheWrite`,
  US dollars per million tokens; as environment variables `Pricing__claude-opus-5-5__Output=20`). A section overrides
  the default field by field, or adds a model. Cost = usage reported by the API × that table, rounded to six decimals
  and stored in `usage_records.cost_usd`.
- **The only default is the default model**, `claude-opus-5-5`: input 4, output 20, cache read 0.20, cache write 5
  (a 5-minute cache write is 1.25 × input). Source: Anthropic's published first-party API prices
  (`platform.claude.com/docs/en/about-claude/pricing` and the prompt-caching page), as listed on 2026-11-03 and
  checked on 2026-12-14. Prices change: whoever runs it with a key checks the page and overrides by configuration.
- **A model without a price costs 0 and logs a warning** naming the `Pricing` key to add; no price is guessed. The
  fake provider always costs 0.
- The **system prompt is cached** (prompt caching on the instructions block), since it is identical for every
  question. The document fragments change per question and are not cached.
- Every answer records input, output, cache-read and cache-write tokens (priced apart), latency, model and provider
  ([database](../database.md#tables)); the owner sees totals per day.

## Consequences

- The cost panel reads stored figures; changing prices affects new records only, which is the honest behaviour.
- The fake provider records cost `0`, so the panel works without a key but shows no real money.
- **Measured (2026-12-14, [evaluation](../evaluation.md)):** US$ 0.30 for 30 questions, 2.7 s average latency, and the
  1,220-token system prompt read from the cache on every answer. The first calls exposed a bug: the SDK prints the
  model name with JSON quotes, so it missed the price table and was stored at US$ 0; fixed, and the evaluation runner
  now stops when a paid answer is priced at 0.
- **It does not guarantee** an exact bill: the stored cost is an estimate from configured prices, not the invoice.
  Prices for the 1-hour cache, fast mode, batch discounts or other platforms (Bedrock, Vertex) are not modelled.
- **Verified (2026-12-14, fake provider):** the priced recorder replaces the provisional one, every answer stores one
  `usage_records` row with cost `0`, and recording the same message twice keeps the first row. The arithmetic for the
  default model (input, output, cache read and write) is covered by unit tests that are written but have not run yet.

## Alternatives considered

- **A cheaper model by default:** lower cost, but the choice belongs to whoever pays, after seeing numbers.
- **Prices only in code:** a release for every price change. Only configuration, with no default: the cost panel
  would show 0 until someone fills the table. The default for one model plus overrides keeps both working.
- **Retrying refusals with another model in our code:** more moving parts than the fallback the server already offers.
- **Caching the fragments too:** they change with every question, so the cache would rarely hit.
