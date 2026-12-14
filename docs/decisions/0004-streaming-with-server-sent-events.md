# 0004. Answers stream with server-sent events; closing the connection cancels

- Status: accepted (implemented; measured with the fake provider)
- Date: 2026-12-14

## Context

A grounded answer takes seconds to write. Showing it as it is written makes the wait readable, and the user needs a
way to stop an answer that is going the wrong way without paying for the rest. The stream carries more than text:
the sources used, citations as they appear, and the usage of the answer.

## Decision

- `POST /conversations/{id}/ask` answers with **`text/event-stream`**. Named events, in order: `start`, `sources`,
  any number of `delta` and `citation`, one `usage`, then `done`; `error` replaces the tail when something fails
  ([api](../api.md#answer-stream-post-conversationsidask)).
- **Cancelling is closing the connection.** The panel aborts its request («Detener»); the API sees the request
  aborted, cancels the model call through the same `CancellationToken`, stores the partial text with
  `stopReason: "cancelled"` and records the usage reported up to that point.
- The panel reads the stream with `fetch` and a stream reader, because the browser's `EventSource` only does `GET`
  and cannot send the bearer token in a header.
- The question is stored before the model is called, so it is in the history even if the answer fails.

## Consequences

- One HTTP request per answer, no extra infrastructure (no WebSocket hub), works through ordinary proxies that do not
  buffer.
- The event list is part of the contract: the panel and the API can be built against it independently.
- **It does not guarantee** that a cancelled answer costs nothing: tokens already generated are billed, and how many
  usage figures the provider reports for a cut stream is not verified yet: the API records what the stream reported
  before the cut (input from its start, output from its last usage update), which can be lower than the bill.
- **It does not guarantee** resuming: a dropped connection is a cancelled answer; there is no event id replay.
- Proxies that buffer responses would turn the stream into one late block; development runs without one, and the
  development guide has to say so.

## Alternatives considered

- **WebSockets / SignalR:** two-way channel and a hub for what is a one-way answer; cancellation is as easy by
  closing the request.
- **Polling a stored answer:** extra endpoint and latency, and the text arrives in jumps.
- **Waiting for the full answer:** simplest, but no feedback for several seconds and no way to stop early.
- **`EventSource` with the token in the query string:** tokens end up in logs and browser history.
