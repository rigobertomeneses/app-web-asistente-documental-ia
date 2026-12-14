# 0002. The answer model behind an interface, with a fake provider by default

- Status: accepted (implemented; the `claude` provider compiles but has not been called yet)
- Date: 2026-12-14

## Context

The assistant must run for anyone who clones the repository, without a provider key and at no cost. The tests must
never call a paid API, and the same answering path has to serve the HTTP endpoint and the evaluation console. The
first project in the portfolio keeps one class per use case; this one follows the same idea in .NET.

## Decision

- **One class per use case** in `UseCases/`: `IngestDocument`, `AskQuestion`, `RecordUsage`. Endpoints validate input,
  check the authorization policy, call the use case and map the result to a response DTO. No mediator library.
- The model hides behind **`IAnswerModel.StreamAsync(AnswerRequest, CancellationToken)`**, which yields
  `AnswerEvent`s (text, citation, usage). Search hides behind `IRetriever`
  ([api](../api.md#shared-server-interfaces-f3-declares-them-tasks-implement-them)).
- Two implementations, picked with **`Ai__Provider`**:
  - `fake` (**default**): deterministic. It quotes the first sentence of the one or two best-ranked fragments, cites
    each quote with its exact text, reports tokens estimated from the text length and cost `0`.
  - `claude`: the Anthropic API ([ADR 0003](0003-citations-from-the-api-not-from-text.md),
    [ADR 0005](0005-model-choice-cost-and-prompt-caching.md)). Needs a key from user-secrets or an environment
    variable; never from a file in the repository.
- `GET /health` reports which provider is active, so a screenshot or a bug report says which one answered.
- The `Eval` console calls the same `AskQuestion` use case without HTTP, with either provider.

## Consequences

- Clone, run, ask: citations, streaming, «I don't know» and the cost panel all work with no key.
- Tests and the evaluation with `--provider fake` are free and repeatable.
- **It does not guarantee** that the fake behaves like the real model: it shows the plumbing (events, citations,
  usage records), not answer quality. Quality is only measured with `claude` in the evaluation, after the cost gate.
- Switching to `claude` changes cost and latency; the panel shows the provider of each record so the two are not mixed.

## Alternatives considered

- **Requiring a key to run:** blocks most people who would look at the repository, and makes tests cost money.
- **Recorded real answers replayed by the fake:** closer to reality, but the recordings would need a paid call to
  create and would go stale with every prompt change.
- **MediatR or a lightweight DDD layer:** an extra dependency or ceremony for three use cases.
