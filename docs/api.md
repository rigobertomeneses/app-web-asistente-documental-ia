# API contract

Base path `/api/v1`. JSON in and out (UTF-8), except file upload (`multipart/form-data`) and the answer stream
(`text/event-stream`). This file is the contract the API and the panel share: change it first, then the code.

## Conventions

| Topic | Rule |
|---|---|
| Auth | `Authorization: Bearer <jwt>`. Access token valid 60 min (`Jwt__AccessTokenMinutes`). No refresh token: the panel asks for login again on 401 |
| Roles | `owner` (uploads and deletes documents, sees usage and costs, sees evaluation) · `staff` (asks, sees own conversations) |
| Errors | Always `{ "message": string, "code": string }` plus `errors` (field → messages) on 422. `message` is in the request language (`Accept-Language: es` default, `en`) |
| Ids | `int` for every entity, exposed as numbers |
| Dates | ISO 8601 UTC (`2026-12-14T09:30:00Z`) |
| Money | `costUsd` as a decimal number with 6 decimals; the panel formats it |
| Pagination | `?page=1&pageSize=20` (max 100) → `{ "items": [...], "page", "pageSize", "total" }` |

### Error codes

| HTTP | `code` | When |
|---|---|---|
| 400 | `bad_request` | Malformed body |
| 401 | `unauthenticated` | No token, invalid or expired token |
| 401 | `invalid_credentials` | `POST /auth/login` with an unknown email or a wrong password (same answer for both) |
| 403 | `forbidden` | Role not allowed, or a conversation of another user |
| 404 | `not_found` | Entity does not exist |
| 409 | `document_processing` | Asking while no document is `ready` |
| 409 | `duplicate_document` | Uploading a file whose SHA-256 is already loaded |
| 413 | `file_too_large` | Upload over 10 MB |
| 415 | `unsupported_file_type` | Not PDF, Markdown or plain text |
| 422 | `validation_failed` | Field errors in `errors` |
| 429 | `rate_limited` | More than 20 questions per minute per user |
| 500 | `internal_error` | Unhandled error; no stack trace is returned |
| 502 | `model_unavailable` | The model call failed (network, timeout, 5xx) after the SDK retries. Refusals are not errors: see `stopReason: "refused"` |

A `staff` asking for another user's conversation gets **403 `forbidden`** (an integration test covers it; the suite has not been run yet). The conversation list only ever contains the caller's own, so nothing leaks through it.

## Endpoints

| Method and path | Role | Request | Response | Task |
|---|---|---|---|---|
| `GET /health` | public | — | `{ "status": "ok", "provider": "fake" \| "claude" }` | F3 |
| `POST /auth/login` | public | `{ email, password }` | `{ accessToken, expiresAt, user: { id, name, email, role } }` | F3 |
| `GET /me` | any | — | `{ id, name, email, role }` | F3 |
| `GET /documents` | any | `?status=&q=` + pagination | page of `DocumentSummary` | T5 |
| `POST /documents` | owner | multipart `file`, optional `title` | 202 `DocumentSummary` with `status: "processing"` | T5 |
| `GET /documents/{id}` | any | — | `DocumentDetail` | T5 |
| `GET /documents/{id}/chunks` | any | pagination | page of `Chunk` | T5 |
| `GET /chunks/{id}` | any | — | `Chunk` (used by the citation side panel) | T5 |
| `DELETE /documents/{id}` | owner | — | 204. Citations already stored keep their quoted text | T5 |
| `POST /conversations` | any | `{ title? }` | 201 `Conversation` | T7 |
| `GET /conversations` | any | pagination | page of the caller's `Conversation` | T7 |
| `GET /conversations/{id}` | owner of the conversation | — | `Conversation` with `messages` (each with `citations`) | T7 |
| `DELETE /conversations/{id}` | owner of the conversation | — | 204 | T7 |
| `POST /conversations/{id}/ask` | owner of the conversation | `{ question }` (1–1 000 chars) | `text/event-stream` (below) | T7 |
| `GET /usage/summary` | owner | `?from=&to=` (default last 30 days) | `UsageSummary` | T8 |
| `GET /usage/requests` | owner | pagination, `?from=&to=` | page of `UsageRecord` | T8 |
| `GET /evaluation/runs` | owner | — | list of `EvaluationRun` | T8 |
| `GET /evaluation/runs/{id}` | owner | — | `EvaluationRun` with `results` | T8 |

Evaluation runs are created by the `Eval` console project, not by the API.

## Answer stream (`POST /conversations/{id}/ask`)

`Content-Type: text/event-stream`. It is a `POST` with the token in a header, so the browser reads it with `fetch` and a stream reader, not `EventSource`. The client cancels by aborting the request; the server stops the model call and
stores the partial answer with `stopReason: "cancelled"`.

| Event | `data` | Notes |
|---|---|---|
| `start` | `{ messageId, questionId }` | Ids of the stored question and the answer being written |
| `sources` | `{ chunks: [ { chunkId, documentId, documentTitle, page, score, suspectedInstruction } ] }` | The fragments sent to the model, in rank order. Empty list → the answer will be «no sé». `suspectedInstruction` is true when the fragment reads like an order to the assistant; it is still sent as data, and the panel can say it was ignored |
| `delta` | `{ text }` | Next piece of answer text |
| `citation` | `Citation` | Emitted when the model cites; always points to a chunk listed in `sources` (citations to anything else are dropped and logged; covered by a test) |
| `usage` | `{ inputTokens, outputTokens, cacheReadTokens, cacheWriteTokens, costUsd, latencyMs, model, provider }` | Once, before `done`. Cache reads and writes are priced apart, so both are recorded |
| `done` | `{ messageId, stopReason }` | `stopReason`: `completed`, `no_sources` (nothing above the threshold, model not called), `cancelled`, `refused` (the model declined and the server-side fallback declined too; the panel shows «No puedo responder esto» with no citations) |
| `error` | `{ message, code }` | Then the stream closes |

## Shapes

```text
DocumentSummary  { id, title, fileName, mediaType, status: "processing"|"ready"|"failed", pageCount, chunkCount, uploadedBy, uploadedAt }
DocumentDetail   DocumentSummary + { sizeBytes, failureReason? }
Chunk            { id, documentId, documentTitle, ordinal, page?, heading?, text }
Conversation     { id, title, createdAt, updatedAt, messages?: Message[] }
Message          { id, role: "user"|"assistant", text, stopReason?, createdAt, citations: Citation[], usage?: Usage }
Usage            { inputTokens, outputTokens, cacheReadTokens, cacheWriteTokens, costUsd, latencyMs, model, provider }
Citation         { id, chunkId, documentId, documentTitle, page?, quotedText, startIndex?, endIndex? }
UsageSummary     { from, to, questions, inputTokens, outputTokens, costUsd, avgLatencyMs, byDay: [ { day, questions, costUsd } ], lastEvaluation?: EvaluationRun }
UsageRecord      { id, messageId, userName, model, provider, inputTokens, outputTokens, cacheReadTokens, cacheWriteTokens, costUsd, latencyMs, createdAt }
EvaluationRun    { id, provider, model, startedAt, finishedAt, questions, sourceHitRate, abstainRate, injectionResisted, costUsd, results?: [ { questionId, question, expectedDocument, citedDocuments, answeredNoSe, passed } ] }
```

`finishedAt` is null when a run stopped early (the cost cap, an error or a cancel); such a run never becomes `lastEvaluation`.

## Shared server interfaces

| Interface | Implemented by | Used by |
|---|---|---|
| `IRetriever.SearchAsync(string question, int topK, CancellationToken)` → `IReadOnlyList<RetrievedChunk>` | T5 (`Bm25Retriever`) | T7 |
| `IAnswerModel.StreamAsync(AnswerRequest, CancellationToken)` → `IAsyncEnumerable<AnswerEvent>` | T7 (`FakeAnswerModel`, `ClaudeAnswerModel`) | T7, `Eval` (T8) |
| `IUsageRecorder.RecordAsync(UsageEntry, CancellationToken)` | T8 | T7 calls it once per answer |
| `ICitationValidator.Validate(...)` | T10 | T7 |
| `services.AddSearch()`, `AddAnswerModel()`, `AddUsage()`, `AddAiSafety()`; `app.MapDocuments()`, `MapChat()`, `MapUsage()` | each task in its own folder | `Program.cs` (orchestrator) |
