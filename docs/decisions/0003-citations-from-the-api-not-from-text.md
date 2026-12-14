# 0003. Citations come from the API, and each one must point to a fragment we sent

- Status: accepted (design; SDK support not verified yet)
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
- **Not verified yet :** whether the official C# SDK exposes document blocks with citations and
  citation deltas while streaming. It is checked by reading the SDK at the start of T7. If it does not, that one call
  goes over HTTP with the documented request shape, and this ADR is updated with what was found.

## Alternatives considered

- **Citations as free text in the answer** («[1]», «(see document X)»): cannot be validated reliably and invites
  invented references.
- **Search result blocks instead of document blocks:** also cite, but document blocks map one to one to our chunks
  and their pages, which is what the side panel needs.
- **Citing whole documents:** too coarse for «open the passage»; the fragment is the unit the user checks.
