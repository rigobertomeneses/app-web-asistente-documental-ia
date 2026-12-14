# 0003. Citations come from the API, and each one must point to a fragment we sent

- Status: accepted (verified with real calls to `claude-opus-5-5` through `Anthropic` 13.20.0; refusals not seen yet)
- Date: 2026-12-14

## Context

The point of the assistant is that every statement can be traced to a document and a fragment, and that tapping the
citation opens that passage. If the model writes references as free text («[doc 3]»), the API would have to parse them
and could not tell a real reference from an invented one. The Anthropic API can receive content as document blocks
with citations enabled and return answer text whose blocks carry structured citations to those documents.

## Decision

- `AskQuestion` sends each retrieved chunk as **its own document block with citations enabled**, titled with the
  document title and page, in rank order. The question goes after them.
- The Claude provider turns the citations it receives into `citation` events: `chunkId`, `documentId`, quoted text
  and, when available, start and end positions ([api](../api.md#answer-stream-post-conversationsidask)).
- **`ICitationValidator`** checks every citation before it is emitted or stored: its index must map to a chunk listed
  in the `sources` event of the same answer. A citation that does not is dropped and logged, never shown.
- The quoted text is copied into `citations.quoted_text`, so a citation survives a deleted document.
- The fake provider emits citations through the same path, so the validator and the panel are exercised without a key.

## Consequences

- The panel never parses answer text to find references; it renders `citation` events as numbered chips.
- A citation can only point to something the user can open with `GET /chunks/{id}`.
- **It does not guarantee** that the cited passage actually supports the sentence: the validator proves the
  citation points to a fragment we sent, not that the claim is right. That is measured by the evaluation set
  (source hit rate), not enforced.
- The SDK exposes everything this needs (see «Verified»), so there is no HTTP fallback path.

## Verified

Read in the official C# SDK, package `Anthropic` 13.20.0 (its XML docs and types), and compiled against it in
`api/src/Api/Ai/Claude/ClaudeAnswerModel.cs`. **Compiled, never called:** no request has gone to the API yet.

| Need | What the SDK exposes |
|---|---|
| Streaming | `client.Beta.Messages.CreateStreaming(MessageCreateParams, CancellationToken)` → `IAsyncEnumerable<BetaRawMessageStreamEvent>`, narrowed with `TryPickStart`, `TryPickContentBlockStart`, `TryPickContentBlockDelta`, `TryPickDelta`, `TryPickStop` |
| One chunk per document, citations on | `BetaRequestDocumentBlock { Source = new BetaPlainTextSource { Data }, Title, Citations = new BetaCitationsConfigParam { Enabled = true } }` in a `BetaUserMessageParam` content list, then a `BetaTextBlockParam` with the question |
| Citations while streaming | `BetaRawContentBlockDelta.TryPickCitations` → `BetaCitationsDelta.Citation`; for plain text, `TryPickBetaCitationCharLocation` gives `DocumentIndex`, `CitedText`, `StartCharIndex`, `EndCharIndex`. `DocumentIndex` is the position of the document block in the request, which maps back to our chunk id |
| Cached system prompt | `System = List<BetaTextBlockParam>` with `CacheControl = new BetaCacheControlEphemeral()` |
| Adaptive thinking and effort | `Thinking = new BetaThinkingConfigAdaptive()` (no `budget_tokens`), `OutputConfig = new BetaOutputConfig { Effort = Effort.Medium }` (`Low`, `Medium`, `High`, `Xhigh`, `Max`) |
| Server-side fallback on refusals | `Fallbacks = new Default()` (the API's `"default"` form; a list of `BetaFallbackParam` is the other variant) with `Betas = ["server-side-fallback-2026-07-01"]`. Only on the beta endpoint: the non-beta `MessageCreateParams` has no `Fallbacks` |
| Refusal | `BetaRawMessageDeltaEvent.Delta.StopReason` (`"refusal"`) and `Delta.StopDetails` (`BetaRefusalStopDetails`: `Category`, `Explanation`, `RecommendedModel`); a fallback hop arrives as a content block that `TryPickBetaFallback` narrows to `BetaFallbackBlock { From, To, Trigger }` |
| Usage | `BetaRawMessageStartEvent.Message.Usage` (`InputTokens`, `OutputTokens`, `CacheReadInputTokens`, `CacheCreationInputTokens`) and cumulative figures in `BetaRawMessageDeltaEvent.Usage` (`BetaMessageDeltaUsage`) |
| Failures | `Anthropic.Exceptions.AnthropicException` and subclasses (`AnthropicApiException`, `AnthropicServiceException`, `AnthropicIOException`, `AnthropicSseException`); the client retries (`MaxRetries`, default 2) before throwing. An error inside an open stream is not retried |

**Gaps and choices:**

- A refusal **in the middle** of an answer keeps the partial text on the same stream and continues with the fallback
  model. The panel has already shown that text and the contract has no event to take it back; only a final
  `refused` discards the stored text. Not measured.
- On a refusal, `stop_details` is read by the SDK but not stored or shown; `stopReason: "refused"` is enough for the
  contract.
- `usage.iterations` (per-hop usage when the fallback ran) is not read: usage is the top-level figure of the attempt
  that produced the answer, so the cost of a declined hop is not recorded.
- The usage recorded for a cancelled answer is what the stream reported before it was cut (input from
  `message_start`, output from the last `message_delta`), which can be lower than what is billed.

## Alternatives considered

- **Citations as free text in the answer** («[1]», «(see document X)»): cannot be validated reliably and invites
  invented references.
- **Search result blocks instead of document blocks:** also cite, but document blocks map one to one to our chunks
  and their pages, which is what the side panel needs.
- **Citing whole documents:** too coarse for «open the passage»; the fragment is the unit the user checks.
