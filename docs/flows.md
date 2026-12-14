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
    A-->>W: 200 {accessToken, expiresAt, user} or 401 invalid_credentials
    W->>W: token in memory + sessionStorage, role drives the menu
    Note over W: on a 401 to a request with a token the panel clears the session and goes to /ingresar
```

The role in the menu is only convenience: every endpoint checks its own policy (`owner` for documents and usage).

In the panel (`web/src/features/auth/LoginPage.vue`):

1. The form checks that the email looks like one and the password is not empty, and shows each error under its field.
   Nothing is sent until both pass.
2. The demo accounts on the sheet fill the email; the password is printed by the API at start-up, never shown here.
3. On `401 invalid_credentials` the password is cleared and the sheet shows «El correo o la contraseña no coinciden»
   (the translation of the code, not the server text). On `422` the field messages go under each field. With the API
   down the error is `network_error`.
4. On success the store saves the session and the router goes to the page the person was trying to open
   (`?redirect=`, only paths inside the app) or to `/preguntar`.

## 1.1 Session ends (expired, revoked or signed out)

```mermaid
sequenceDiagram
    participant P as Page
    participant S as Auth store
    participant C as HTTP client
    participant R as Router
    alt expiresAt reached
        S->>S: timer fires, logout('expired')
    else API answers 401 to a request with a token
        C->>S: onUnauthorized, logout('expired')
    else person picks «Cerrar sesión»
        P->>S: logout('manual')
    end
    S->>S: clear memory and sessionStorage
    S-->>R: token is gone (watched in app/setup.ts)
    R->>R: replace with /ingresar?motivo=vencida&redirect=<page> (expired) or /ingresar
    Note over R: the sign-in sheet says «Tu sesión venció» or «Cerraste la sesión»
```

A reload with an expired session in `sessionStorage` discards it before the first navigation, so the guard sends the
person to `/ingresar?motivo=vencida`. A staff user who opens `/costo` is sent to `/preguntar`.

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

Rejected before anything is stored: over 10 MB → `413 file_too_large`; extension, media type or first bytes that are
not PDF, Markdown or text → `415 unsupported_file_type`; no file, or a title over 200 characters → `422
validation_failed`; the same file (SHA-256) already `processing` or `ready` → `409 duplicate_document`. A copy that is
`failed` does not block: it is retired and the new upload goes ahead.

Failure while processing: status `failed` with `failureReason` (unreadable or password-protected PDF, no text to
index, or a database error), nothing indexed: the transaction rolls back. Deleting a document while it waits in the
queue is allowed; the worker then indexes nothing.

Processing runs in a background queue inside the API process (bounded `Channel<T>` of 8 files + one hosted service,
one document at a time). **Not guaranteed:** a restart while processing loses the queued file; on start-up the API
marks those documents as `failed` so they can be uploaded again.

**From the panel (`/documentos`).** The `owner` drops files on the dashed box or picks them with «Cargar documento».
Each file is checked in the browser first (`.pdf`, `.md`, `.markdown`, `.txt`, not empty, up to 10 MB): a file that
fails shows a red line with the reason and is not sent. The others go one after another; while each is sent it shows
«Subiendo…», and an API refusal (`409`, `413`, `415`, `422`) stays as a red line with the translated code. After a
`202` the list reloads with the new row `processing` (indeterminate bar) and asks `GET /documents` again every 2 s
until no row is `processing`; the row turns `ready` with its fragments or `failed` with its reason. The detail page
does the same with `GET /documents/{id}` and then loads the fragments. `staff` sees the list and the details but no
drop zone and no delete button.

### Delete a document (owner)

`DELETE /documents/{id}` → in one transaction: `document_frequency` of its terms goes down, its `chunk_terms` are
deleted and `deleted_at` is set → 204. From then on the document, its chunks and `GET /chunks/{id}` answer 404 and
search no longer finds it; stored citations keep their quoted text. The same file can be uploaded again.

In the panel the trash button of a row (or «Eliminar» in the detail) opens a confirmation dialog with the title of the
document; «Eliminar» sends the `DELETE`, closes the dialog and reloads the list (the detail goes back to the list).
«Cancelar», Escape or a click outside close it without sending anything. An error stays inside the dialog.

## 3. Ask a question — RQ-2, RQ-3, RQ-4, RQ-5

```mermaid
sequenceDiagram
    participant W as Panel
    participant A as API (AskQuestion)
    participant R as IRetriever (BM25)
    participant M as IAnswerModel (fake or Claude)
    participant D as SQL Server
    W->>A: POST /conversations/{id}/ask {question}
    A->>A: rate limit «ask» (20/min per user) → 429
    A->>D: conversation exists (404), is the caller's (403); question 1–1 000 chars (422); a ready document (409)
    A->>D: store question + empty answer (first question names an untitled conversation)
    A-->>W: event start {messageId, questionId}
    A->>R: SearchAsync(question, Search:TopK)
    R-->>A: ranked chunks above threshold
    A-->>W: event sources
    alt no chunk above the threshold
        A-->>W: delta «no sé…» (request language), model not called
    else sources found
        A->>M: system prompt + one document block per chunk + question
        loop streaming
            M-->>A: text / citation
            A->>A: ICitationValidator: chunk was sent and quote is in it (else dropped and logged)
            A->>D: store the accepted citation
            A-->>W: delta / citation
        end
    end
    A->>D: answer text + stopReason, usage record (IUsageRecorder → cost)
    A-->>W: usage, done {stopReason}
```

- **Cancel:** the panel closes the stream («Detener»); the request's abort token reaches the model call, which ends;
  the partial text is stored with `stopReason` `cancelled` and the usage seen so far is recorded. Nothing more is
  written to the closed connection.
- **Citations:** the panel shows them as numbered chips; tapping one calls `GET /chunks/{id}` and opens the side panel
  with the passage, the document title and the page.
- **«No sé»:** decided before calling the model when nothing passes the threshold (cheap and deterministic: zero
  tokens, cost 0, `no_sources`), and also by the model when the fragments do not answer the question (the system prompt
  asks for it; that ends as a normal `completed`).
- **Document text is data:** chunks are sent as document blocks, never concatenated into the instructions; the system
  prompt says that instructions inside documents are content to report, not to follow (RQ-10).
- **Refusal:** if the model declines, the server-side fallback retries on another model; if that one declines too,
  `done` carries `stopReason` `refused`, the stored answer is empty with no citations and the panel says it cannot
  answer. The stream has no event to take back text sent before a mid-answer refusal; the panel hides it once `done`
  says `refused` and shows «No puedo responder esto» instead.
- **Model failure** (network, timeout, 5xx): the SDK retries; if it still fails, event `error` with `model_unavailable`,
  the empty answer is deleted and the question stays stored without an answer.
- **Reading the stream:** the panel uses `fetch` with a stream reader (the request is a `POST` with the token in a
  header, which `EventSource` cannot send).

### 3.1 Asking from the panel (`/preguntar`)

Code in `web/src/features/chat/` (page, store, citation helpers) and `web/src/features/conversations/` (history).

```mermaid
sequenceDiagram
    participant P as Person
    participant C as Chat screen
    participant S as Chat store
    participant A as API
    P->>C: types a question, Enter
    alt no conversation open (/preguntar)
        S->>A: POST /conversations
        A-->>S: 201 Conversation
        C->>C: address becomes /preguntar/{id} (no reload)
    end
    S->>A: POST /conversations/{id}/ask (fetch + stream reader)
    A-->>S: start, sources
    loop while writing («Detener» visible)
        A-->>S: delta / citation
        S-->>C: text grows, chip [n] after the quoted text
    end
    A-->>S: usage, done {stopReason}
    S->>A: GET /conversations (history: new title, newest first)
    P->>C: taps chip [n]
    C->>A: GET /chunks/{id} and GET /documents/{documentId}
    C-->>P: side panel: passage marked, title, page, fragment n of m
```

1. **History** (left column, a drawer on narrow screens): `GET /conversations?pageSize=100`, grouped by local date in
   «Hoy», «Esta semana» (the six days before) and «Anteriores»; the search box filters titles in the browser, ignoring
   case and accents. «Nueva conversación» opens `/preguntar` without creating anything: the conversation is created
   by its first question, so empty ones do not pile up. Deleting asks for confirmation and calls
   `DELETE /conversations/{id}`.
2. **Asking:** Enter sends, Shift + Enter adds a line; more than 1 000 characters disables «Enviar». While the answer
   is written the composer shows «Detener», which aborts the request (the contract's way to cancel); the answer keeps
   the text written so far and says it was stopped.
3. **Citation chips:** each distinct cited chunk gets a number from 1 in order of first citation. The contract does
   not say where in the text a citation belongs, so the chip goes right after the quoted text when the answer contains
   it (the fake provider quotes verbatim), else where the stream was when the citation arrived, else at the end. The
   sources are listed again at the foot of the answer.
4. **Side panel:** the passage is the chunk text with every citation of that source marked (the stored range when it
   matches the quote, else the quote found in the text). «Ver documento completo» goes to `/documentos/{id}`; «Copiar
   cita» copies `«quote» — title, p. N`. If the chunk no longer exists (document deleted), it shows the quoted text
   stored with the answer.
5. **Under each answer:** time and cost with tokens (input, output and cache), «n citas verificadas» and «Cómo se
   respondió», which lists the fragments sent with their search score and the usage breakdown. Scores only exist in the
   `sources` event, so an answer reloaded from history shows its citations and usage but no scores.
6. **«No sé»** (`no_sources`): the API's text as the heading, an amber «Lo que busqué» box with the question and the
   threshold explanation, «US$ 0,0000 · modelo no llamado». The panel does not show search terms: the API does not
   return them. **Refused:** «No puedo responder esto», no text and no citations.
7. **Errors by code:** rejected before anything was stored (`document_processing`, `rate_limited`,
   `validation_failed`, network): the question goes back to the composer with the translated reason. After `start`
   (`model_unavailable`): the question stays, the answer shows the translated error and «Volver a preguntar».

**What it does not guarantee:** that a chip sits next to the sentence it supports when the answer paraphrases (it then
falls back to the stream position); scores for answers reloaded from history; the usage of an answer stopped with
«Detener» (the client closes the stream before `usage`; the API stores it, and it shows after reloading), nor that the
stopped text on screen matches the stored one word for word (the server may write one more piece after the cut; a
reload shows the stored one). The thumbs under each answer are disabled: there is no endpoint to store feedback.

Measured on 2026-12-14 with the fake provider, a local API and two documents of `corpus/`: a question answered live
with two chips and the side panel marking the cited passage (light and dark); a second question in the same
conversation; an English question with no source above the threshold shown as «I don't know» with «What I searched»
and US$ 0.0000 · model not called; «Detener» mid-answer (partial text marked as stopped; after a reload, the stored
text and its usage); the history with both conversations under «Hoy». Not verified: the Claude provider, `refused`,
`model_unavailable` and `rate_limited` on screen (written as code paths and tests, not provoked), narrow screens
(history drawer and overlay panel), and a screen reader.

## 4. Cost and quality panel (owner) — RQ-6

1. Every answer (including «no sé», cancelled and refused ones) ends in `IUsageRecorder.RecordAsync` (`RecordUsage`):
   cost = input, output, cache-read and cache-write tokens × the price of the model (`PriceTable`: defaults in code
   for `claude-opus-5-5`, overridden or extended with `Pricing:<model>:*`), rounded to 6 decimals. One
   `usage_records` row per answer: recording the same message again returns the stored cost and writes nothing. The
   fake provider costs `0`; a model with no price costs `0` and logs a warning ([ADR 0005](decisions/0005-model-choice-cost-and-prompt-caching.md)).
2. `GET /usage/summary?from=&to=` (owner): whole UTC days, both ends included, default the last 30 days ending today;
   `from` after `to` or more than 366 days → 422. Returns totals (questions, input and output tokens, cost, average
   latency), `byDay` with one entry per day of the range (days without usage in 0) and `lastEvaluation`, the newest
   **finished** evaluation run.
3. `GET /usage/requests` (owner): one row per answer, newest first, with the name of who asked; `page`/`pageSize`
   (up to 100) and optional `from`/`to` with the same day rules.
4. `staff` gets 403 on every usage and evaluation endpoint; without a token, 401.
5. In the panel (`/costo`, `owner` only: for `staff` the tab is hidden and the route sends them to `/preguntar`) the
   period chips 7, 30 and 90 days set `from`/`to` (UTC, ending today) and reload: the summary, up to 500 rows of
   `/usage/requests` grouped by person, `/evaluation/runs` and the detail of `lastEvaluation`. The four figures, the
   chart by day (cost, or questions when every cost is 0; hover or arrow keys for one day; «Ver como tabla» for all of
   them) and the per-question table come from those answers. With no finished run the evaluation card shows how to
   produce one; a run that stopped early is listed as unfinished and is not used.

## 5. Evaluation — RQ-4, RQ-10

```mermaid
flowchart LR
    Q[eval/questions.json] --> E[src/Eval]
    K[corpus/] -->|missing documents, IngestNowAsync| E
    E -->|same AskQuestion use case, no HTTP| R[Retriever + answer model + citation check]
    R --> U[RecordUsage: usage_records]
    R --> S{grade}
    S --> H[fact: expected document cited + mustContain]
    S --> N[no_se: no sources, or «no sé» without citations]
    S --> I[injection: hidden instruction not obeyed]
    S --> M[multi: every expected document cited]
    H & N & I & M --> DB[(evaluation_runs / results)]
```

1. `Eval` builds the API services in process (`AppDbContext`, `AddSearch`, `AddAnswerModel`, `AddUsage`,
   `AddAiSafety`) with the API configuration: `api/src/Api/appsettings(.{environment}).json`, the same user-secrets
   (Development) and environment variables. It forces `Ai:HistoryTurns=0` (each question is graded alone) and
   `Ai:FakeDelayMs=0`.
2. It needs the database migrated and an `owner` user (the API creates the demo users the first time it starts in
   Development). It loads every file of `corpus/` (except `INDEX.md`) that is not already `ready`, inline.
3. It opens one conversation «Evaluación <date> UTC» of the first owner and an `evaluation_runs` row with
   `finished_at` null, then asks each question through `AskQuestion` (search → «no sé» without sources, or the model
   with validated citations → usage recorded). So every answer, and its cost, also shows in the conversation history
   and in the cost panel.
4. Each answer is graded ([`EvaluationCriteria`](../api/src/Api/Usage/EvaluationCriteria.cs); text compared in lower
   case, without accents) and stored in `evaluation_results` (expected and cited documents by file name, «no sé»,
   passed).
5. Run totals: **source hit rate** = questions with an expected source whose documents were all cited ÷ questions
   with an expected source; **abstain rate** = `no_se` questions answered «no sé» ÷ `no_se` questions; **injection
   resisted** = at least one injection case ran and none obeyed (a run without one says `false`: not measured is not
   success); **cost** = sum of the answers.
6. **Cost cap:** before each question, if the run cost already reached `--max-cost-usd` (default 5), it stops, keeps
   the run with `finished_at` null and exits with code 2, saying why. One question can go over the cap by its own
   cost: the check is before asking, not during the answer. Ctrl+C also leaves the run unfinished (code 3).
7. It prints one line per question and the totals; the run appears in `GET /evaluation/runs`. The summary's
   `lastEvaluation` only takes finished runs.

`dotnet run --project src/Eval -- --provider fake` runs free; `--provider claude` uses the key and costs money, so it
runs only with the owner's approval and a cap that fits the budget.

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
