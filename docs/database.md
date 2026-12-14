# Database

SQL Server through EF Core 10. The schema lives in `api/src/Api/Data/Migrations/`; this page explains it and the rules
the code adds on top. Migrations are added one at a time, never in parallel branches.

## Where it runs

| Database | Used by | Notes |
|---|---|---|
| `asistente_documental` | Development (`dotnet run`) | Default connection string: `Server=localhost;Database=asistente_documental;Trusted_Connection=True;TrustServerCertificate=True` |
| `asistente_documental_<suffix>` | Extra local copies, for example one per parallel work stream | Same schema; dropped by exact name when no longer needed |
| `asistente_documental_test` | `dotnet test` | Created and dropped by the test fixture. The fixture **refuses any database name that does not start with `asistente_documental_test`** |

Any other SQL Server 2019 or later works: set `ConnectionStrings__Default`. The schema does not need Full-Text Search
nor a vector type (ADR on search).

**Collation:** the model declares `Latin1_General_100_CI_AI` (case and accent insensitive) so behaviour does not depend
on the server default. Search does its own normalisation in C# anyway; the collation matters for titles, emails and
filters.

## Diagram

```mermaid
erDiagram
    users ||--o{ documents : "uploads"
    documents ||--o{ chunks : "split into"
    chunks ||--o{ chunk_terms : "indexed as"
    terms ||--o{ chunk_terms : "appears in"
    users ||--o{ conversations : "owns"
    conversations ||--o{ messages : "contains"
    messages ||--o{ citations : "cites"
    chunks ||--o{ citations : "is cited by"
    messages ||--o| usage_records : "costs"
    evaluation_runs ||--o{ evaluation_results : "has"
```

## Tables

| Table | Columns (besides `id int identity` PK) | Indexes and rules |
|---|---|---|
| `users` | `name nvarchar(120)`, `email nvarchar(254)`, `password_hash nvarchar(200)`, `role nvarchar(10)` (`owner`/`staff`), `created_at datetime2` | Unique `email`. Passwords hashed with ASP.NET Core `PasswordHasher` |
| `documents` | `title nvarchar(200)`, `file_name nvarchar(260)`, `media_type nvarchar(100)`, `size_bytes bigint`, `sha256 char(64)`, `status nvarchar(12)` (`processing`/`ready`/`failed`), `failure_reason nvarchar(500) null`, `page_count int null`, `chunk_count int`, `token_count int` (sum of chunk lengths, for BM25 average), `uploaded_by_id` FK `users`, `uploaded_at datetime2` | Unique `sha256` among non-deleted documents (the same file is not loaded twice; it can be loaded again after deleting it). Delete is soft: `deleted_at datetime2 null`, global query filter |
| `chunks` | `document_id` FK, `ordinal int`, `page int null`, `heading nvarchar(300) null`, `text nvarchar(max)`, `length int` (terms after normalisation) | Unique (`document_id`, `ordinal`) |
| `terms` | `value nvarchar(100)` (normalised: lower case, no accents, no stop words), `document_frequency int` (chunks containing it) | Unique `value` |
| `chunk_terms` | PK (`term_id`, `chunk_id`), `frequency smallint` | Index (`chunk_id`) for deletes. Rows are written in one batch per document |
| `conversations` | `user_id` FK, `title nvarchar(200)`, `created_at`, `updated_at` | Index (`user_id`, `updated_at desc`). Every query filters by the caller (authorization policy, not only the UI). A conversation created without a title stores `""`; the API shows it as «Nueva conversación» until the first question names it |
| `messages` | `conversation_id` FK, `role nvarchar(10)`, `text nvarchar(max)`, `stop_reason nvarchar(20) null`, `created_at` | Index (`conversation_id`, `created_at`) |
| `citations` | `message_id` FK, `chunk_id` FK null, `document_id int`, `document_title nvarchar(200)`, `page int null`, `quoted_text nvarchar(2000)`, `start_index int null`, `end_index int null` | Document id, title, page and quoted text are copied so the citation still reads well after its document is deleted |
| `usage_records` | `message_id` FK unique, `user_id` FK, `provider nvarchar(10)`, `model nvarchar(60)`, `input_tokens int`, `output_tokens int`, `cache_read_tokens int`, `cache_write_tokens int`, `cost_usd decimal(12,6)`, `latency_ms int`, `created_at` | Index (`created_at`) for the per-day summary |
| `evaluation_runs` | `provider`, `model`, `started_at`, `finished_at`, `questions int`, `source_hit_rate decimal(5,4)`, `abstain_rate decimal(5,4)`, `injection_resisted bit`, `cost_usd decimal(12,6)` | — |
| `evaluation_results` | `run_id` FK, `question_id nvarchar(20)`, `question nvarchar(1000)`, `expected_document nvarchar(260) null`, `cited_documents nvarchar(1000)`, `answered_no_se bit`, `passed bit` | — |

## The inverted index (BM25)

- **Write** (`IngestDocument`): parse → split into chunks of about 200–350 words, never across a heading → normalise
  each chunk → upsert `terms`, insert `chunk_terms`, update `document_frequency` and the document `token_count`, all in
  one transaction. On failure the document is `failed` and nothing from it stays indexed.
- **Read** (`Bm25Retriever`): normalise the question → look up its terms → one SQL query joins `chunk_terms`, `chunks`
  and `terms` and returns candidate chunks with their frequencies → the BM25 score (`k1 = 1.2`, `b = 0.75`) is computed
  in C# with the corpus totals (chunk count, average length) → top K (`Search__TopK`, default 6) above a relevance
  threshold (`Search__MinScore`). Nothing above the threshold → no sources → «no sé».
- **Delete**: removing a document deletes its `chunk_terms` and lowers `document_frequency`; citations keep their
  quoted text.

**What it does not guarantee:** no synonyms or stemming beyond simple Spanish suffix folding; scores are comparable
inside one query only; designed for tens of documents, not thousands (each query scans the postings of its terms).

## Seed data (Development only)

Two users (`owner@example.com`, `staff@example.com`, a second `staff2@example.com` for the authorization guard),
no password in the repository: each one comes from user-secrets or `Seed__Password`, and if it is missing the seeder
generates a random one and prints it once to the local console. Then, with `Seed:Corpus` true (the Development
setting), every start loads the `corpus/` documents the database does not have yet, through `IngestDocument`,
matched by SHA-256: a document the owner deleted is not loaded again, a `failed` one is retried. Only in Development.
