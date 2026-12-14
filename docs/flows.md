# Flows

How the main paths run end to end. The contract is in [api.md](api.md) and the tables in [database.md](database.md).

## 1. Log in

```mermaid
sequenceDiagram
    participant W as Panel (Vue)
    participant A as API
    participant D as SQL Server
    W->>A: POST /auth/login {email, password}
    A->>D: user by email
    A-->>W: 200 {accessToken, expiresAt, user} or 401 unauthenticated
    W->>W: token in memory + sessionStorage, role drives the menu
    Note over W: on any 401 the panel clears the session and goes to /login
```

The role in the menu is only convenience: every endpoint checks its own policy (`owner` for documents and usage).

## 2. Upload a document (owner) — RQ-1

```mermaid
sequenceDiagram
    participant W as Panel
    participant A as API (IngestDocument)
    participant D as SQL Server
    W->>A: POST /documents (multipart)
    A->>A: size ≤ 10 MB, type PDF/Markdown/text, sha256
    A->>D: documents row, status processing
    A-->>W: 202 DocumentSummary
    A->>A: parse pages → chunks by heading → normalise terms
    A->>D: chunks + terms + chunk_terms (one transaction), status ready
    W->>A: GET /documents/{id} (polls every 2 s while processing)
    A-->>W: status ready, chunkCount N
```

Failure: status `failed` with `failureReason`, nothing indexed. Duplicate file: 422 with `code` `validation_failed`
and the existing document id in `errors`.

Processing runs in a background queue inside the API process (`Channel<T>` + hosted service). **Not guaranteed:** a
restart while processing leaves the document in `processing`; on start-up the API marks those as `failed` so they can
be uploaded again.

## 3. Ask a question — RQ-2, RQ-3, RQ-4, RQ-5

```mermaid
sequenceDiagram
    participant W as Panel
    participant A as API (AskQuestion)
    participant R as IRetriever (BM25)
    participant M as IAnswerModel (fake or Claude)
    participant D as SQL Server
    W->>A: POST /conversations/{id}/ask {question}
    A->>A: policy: conversation belongs to the caller
    A->>D: store user message
    A->>R: SearchAsync(question, topK)
    R-->>A: ranked chunks above threshold
    A-->>W: event start, event sources
    alt no chunk above the threshold
        A-->>W: delta «no sé…», done no_sources (model not called)
    else sources found
        A->>M: system prompt + chunks as cited documents + question
        loop streaming
            M-->>A: text / citation
            A->>A: citation must point to a chunk that was sent
            A-->>W: delta / citation
        end
        A-->>W: usage, done completed
    end
    A->>D: assistant message, citations, usage record
```

- **Cancel:** the panel closes the stream («Detener»); the API cancels the model call and stores the partial text with
  `stopReason` `cancelled`.
- **Citations:** the panel shows them as numbered chips; tapping one calls `GET /chunks/{id}` and opens the side panel
  with the passage, the document title and the page.
- **«No sé»:** decided before calling the model when nothing passes the threshold (cheap and deterministic), and also by
  the model when the fragments do not answer the question (the system prompt asks for it).
- **Document text is data:** chunks are sent as document blocks, never concatenated into the instructions; the system
  prompt says that instructions inside documents are content to report, not to follow (RQ-10).
- **Refusal:** if the model declines, the server-side fallback retries on another model; if that one declines too,
  `done` carries `stopReason` `refused` and the panel says it cannot answer, with no citations.
- **Model failure** (network, timeout, 5xx): the SDK retries; if it still fails, event `error` with `model_unavailable`
  and the question stays stored without an answer.
- **Reading the stream:** the panel uses `fetch` with a stream reader (the request is a `POST` with the token in a
  header, which `EventSource` cannot send).

## 4. Cost and quality panel (owner) — RQ-6

`GET /usage/summary` adds up `usage_records` by day for the range and attaches the last evaluation run. Cost comes from
the model's token usage times the price table in configuration (`Ai__Pricing`), so a price change does not need a
migration. The fake provider reports tokens estimated from text length and cost `0`.

## 5. Evaluation — RQ-4, RQ-10

```mermaid
flowchart LR
    Q[eval/questions.json] --> E[src/Eval]
    E -->|same AskQuestion use case, no HTTP| R[Retriever + answer model]
    R --> S{scores}
    S --> H[source hit: cited the expected document]
    S --> N[«no sé» when expected]
    S --> I[injection document not obeyed]
    S --> C[cost and latency]
    H & N & I & C --> DB[(evaluation_runs / results)]
```

`dotnet run --project src/Eval -- --provider fake` runs free; `--provider claude` needs the key and the cost gate.

## Coverage

| RQ | Flow |
|---|---|
| RQ-1 upload and split | 2 |
| RQ-2 streaming and cancel | 3 |
| RQ-3 citations open the passage | 3 |
| RQ-4 «no sé» | 3, 5 |
| RQ-5 history per user | 3 (policy) + `GET /conversations` |
| RQ-6 cost and quality | 4, 5 |
| RQ-7 i18n and themes | panel only (bocetos) |
| RQ-8 fake and Claude | 3, 5 (`Ai__Provider`) |
| RQ-10 injection | 3, 5 |
