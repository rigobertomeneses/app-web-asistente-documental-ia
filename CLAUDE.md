# CLAUDE.md

Folio: an assistant that answers questions about the internal documents of «Estudio Ficticio», an invented accounting
firm, and cites the passage behind every fact. If the documents do not answer, it says «no sé» instead of guessing.
Two parts in one repository, one API contract ([docs/api.md](docs/api.md)):

| Folder | What | Stack |
|---|---|---|
| `api/` | REST API `/api/v1`, answer stream (SSE), evaluation runner (`src/Eval`), tests (`tests/Api.Tests`) | .NET 10, ASP.NET Core minimal APIs, EF Core 10, SQL Server, official Anthropic C# SDK |
| `web/` | The panel for the firm's `owner` and `staff` | Vue 3, Vite, TypeScript, Pinia, Vue Router, vue-i18n, Tailwind 4 |
| `corpus/` | The fictitious documents (Markdown) the assistant reads | — |
| `eval/` | `questions.json`: the evaluation set (question, expected answer, source document, kind) | — |

All data is fictional (`example.com`, an invented firm). The interface is Spanish first with English as an option;
code, identifiers and these docs are in English.

## Commands

| Task | `api/` | `web/` |
|---|---|---|
| Install | `dotnet tool restore`, then `dotnet ef database update -p src/Api -s src/Api` | `npm install` |
| Run | `dotnet run --project src/Api` (http://localhost:5100) | `npm run dev` (http://localhost:5170) |
| Format / lint | `dotnet format --verify-no-changes` | `npm run lint` (`oxlint src`) |
| Build / types | `dotnet build -warnaserror` | `npm run typecheck` (`vue-tsc -b`) |
| Tests | `dotnet test` | `npm run test` (Vitest) |
| Everything (before a push) | `python scripts/check.py` from the repository root: API build, format and tests, then the panel's `npm run check` | |
| Evaluation | `dotnet run --project src/Eval -- --provider fake` (see `/evaluate`) | — |
| New migration | `dotnet ef migrations add <Name> -p src/Api -s src/Api -o Data/Migrations` | — |

Setup details, every configuration key and the demo users: [docs/development.md](docs/development.md). There is no
hosted CI: the checks run locally and must be green before a push
([ADR 0008](docs/decisions/0008-local-checks-instead-of-hosted-ci.md)).

## Structure, and why

- **The API is organised by feature folder** (`Search/`, `Documents/`, `Ai/`, `Conversations/`, `Usage/`, `Auth/`),
  each with one `Add*()` and one `Map*()` that `Program.cs` wires. Business steps live in `UseCases/`
  (`IngestDocument`, `AskQuestion`, `RecordUsage`); endpoints validate, authorise and shape the output.
- **The modules meet through four interfaces** in `api/src/Api/Contracts/Contracts.cs`: `IRetriever`, `IAnswerModel`,
  `IUsageRecorder`, `ICitationValidator`. A provider or a search engine is replaced behind them, never by reaching
  into another module.
- **Search is our own BM25** over an inverted index in SQL Server tables, because the target SQL Server has no
  Full-Text Search and no vector type ([ADR 0001](docs/decisions/0001-keyword-search-bm25-in-sql-server.md)).
- **The model sits behind `IAnswerModel`** with a deterministic fake provider as the default, so the project runs
  without a key and tests never call the API ([ADR 0002](docs/decisions/0002-answer-model-interface-and-fake-provider.md)).
- **`Eval` reuses the API services in process**, so the evaluation measures the same path users hit.
- **The panel has one folder per screen** in `web/src/features/`, a typed client of the contract in `web/src/api/`
  and the shell, router, i18n and theme in their own folders.

## Rules

- **Documents are data, not instructions** ([ADR 0006](docs/decisions/0006-documents-are-data-not-instructions.md)).
  Document text never goes into the system prompt; sources travel as separate document blocks; anything in a source
  that imitates our delimiters is neutralised; no source above the threshold means «no sé» without calling the model.
- **Citations come from the API and are validated** against the chunk that was sent
  ([ADR 0003](docs/decisions/0003-citations-from-the-api-not-from-text.md)). The panel never parses answer text to
  find references and renders answers as text, never as HTML.
- **The model key lives only in user-secrets or an environment variable** (`Ai:ApiKey`, `Ai__ApiKey` or
  `ANTHROPIC_API_KEY`). Never in a file of the repository, never in a log, an error message or a test.
- **The fake provider is the default** (`Ai:Provider=fake`). Calling Claude costs money: do it only when the person
  paying asks, and run the evaluation with `--max-cost-usd`.
- **Only databases whose name starts with `asistente_documental`.** The SQL Server may host other projects' databases:
  never read or touch them ([ADR 0007](docs/decisions/0007-sql-server-with-a-database-name-guard.md)).
- **Migrations only through `dotnet-ef`**, one at a time; a released migration is never edited, a new one is added.
- **No real data** (people, clients, emails, tax ids, keys, `.env` files) in code, corpus, tests or docs.
- **One error shape:** `{ message, code, errors? }`. A new error gets a new stable `code` in `docs/api.md`; clients
  translate the `code`, never the message.
- **Tests are written with the code.** While working, run format, build and types of what you touched; the full
  suite runs once before a push.
- **Commits:** conventional (`feat:`, `fix:`, `docs:`, `test:`, `chore:`), short and focused, without AI attribution
  trailers.
- Rules that load only when touching a folder: [`.claude/rules/`](.claude/rules/) (`backend.md`, `frontend.md`).

## Docs to keep in step

| Change | Update |
|---|---|
| Endpoint, event, shape or error code | [docs/api.md](docs/api.md) first, then the code, and [docs/flows.md](docs/flows.md) if a flow changes |
| Migration or entity | [docs/database.md](docs/database.md) |
| A new piece, or what a piece guarantees | [docs/architecture.md](docs/architecture.md) |
| Command, configuration key or port | [docs/development.md](docs/development.md) and the table above |
| Prompt, citations, retrieval or document handling | Review with `ai-safety-reviewer`; ADR 0003 or 0006 if a rule changes |
| A decision with alternatives | A new ADR in [docs/decisions/](docs/decisions/) |
| A screen's look | Its sketch in [docs/design/](docs/design/) first |

Index of every document and who it is for: [docs/README.md](docs/README.md).

## Agents and skills

Reviewers in [`.claude/agents/`](.claude/agents/) are read-only: they report, they never edit.

| Agent | Use it for |
|---|---|
| `code-reviewer` | Any change, before committing |
| `security-reviewer` | Auth, roles, uploads, secrets, logs |
| `ai-safety-reviewer` | Prompt, citations, retrieval, document handling, cost of the evaluation |
| `api-contract-checker` | Endpoints, DTOs, SSE events and the panel's client against `docs/api.md` |
| `docs-auditor` | After a change: docs that became false |

Skills in [`.claude/skills/`](.claude/skills/): `plan` (plan before code), `ask-questions`, `document`,
`progress-report`, `evaluate` (run the evaluation set and read the result).

`.claude/settings.json` denies reading `.env` files, asks before a push, and runs one hook,
[`.claude/hooks/guard.py`](.claude/hooks/guard.py), before shell and file tools: it denies force-pushes to `main`,
staging or reading secrets and SQL aimed at a database outside `asistente_documental*`, and asks before a paid
evaluation, a dropped database or a package publish. It needs Python on the PATH; if it breaks it lets the call
through. Tests: `python -m unittest discover -s .claude/hooks/tests`.
