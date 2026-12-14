# Development

## Requirements

| Tool | Version used |
|---|---|
| .NET SDK | 10.0.302 |
| Node.js | 26.13 |
| SQL Server | 2019 or later (Developer edition works). No Full-Text Search needed |

## Run locally

```bash
# API (http://localhost:5100)
cd api
dotnet tool restore
dotnet ef database update -p src/Api -s src/Api      # creates asistente_documental if missing
dotnet user-secrets set "Seed:Password" "<a password for the demo users>" --project src/Api
dotnet run --project src/Api

# Panel (http://localhost:5170)
cd web
npm install
npm run dev
```

The connection string defaults to `Server=localhost;Database=asistente_documental;Trusted_Connection=True;TrustServerCertificate=True`;
override it with `ConnectionStrings__Default`. Without `Seed:Password` the demo users get a random password that is
printed once in the API console. Lost it? Set `Seed:Password` and restart: in Development the demo accounts are
reset to the configured password.

## Configuration

| Key | Default | Notes |
|---|---|---|
| `ConnectionStrings:Default` | local `asistente_documental` | Every database name used by this project starts with `asistente_documental` |
| `Jwt:SigningKey` | random per process in Development | Required outside Development (32+ characters) |
| `Jwt:AccessTokenMinutes` | 60 | |
| `Seed:Password` | random, printed once | Development only; when set, also resets the demo accounts to it on start |
| `Seed:Corpus` | `true` in `appsettings.Development.json`, `false` otherwise | Development only: on start, loads the files of `corpus/` whose SHA-256 is not stored yet, inline through the ingest use case. A second start loads nothing; a document the owner deleted is not loaded again; one that failed is retried |
| `Seed:CorpusPath` | first `corpus/` folder found walking up from the API folder | Absolute, or relative to the API folder. A missing folder is logged and skipped |
| `Ai:Provider` | `fake` | `fake` needs no key and no network; `claude` calls the Claude API |
| `Ai:Model` | `claude-opus-5-5` | |
| `Ai:ApiKey` | — | Only with `Ai:Provider=claude`. User-secrets, `Ai__ApiKey` or `ANTHROPIC_API_KEY`, never a file in the repository |
| `Ai:Effort` | `medium` | Claude only: thinking effort (`low`, `medium`, `high`, `xhigh`, `max`); thinking is adaptive, never a token budget |
| `Ai:MaxTokens` | 16000 | Claude only: output cap of one answer |
| `Ai:FakeDelayMs` | 25 | Fake only: pause between streamed pieces, so the panel shows the text arriving |
| `Ai:HistoryTurns` | 3 | Previous question/answer pairs sent with a new question |
| `Pricing:<model>:Input`, `:Output`, `:CacheRead`, `:CacheWrite` | `claude-opus-5-5`: 4, 20, 0.20, 5 | US dollars per million tokens; overrides the default field by field or adds a model (`Pricing__claude-opus-5-5__Output=20`). A model without a price costs 0 and logs a warning. Defaults and their source: [ADR 0005](decisions/0005-model-choice-cost-and-prompt-caching.md) |
| `Search:TopK` | 6 | Fragments sent to the model |
| `Search:MinScore` | 1.5 | BM25 threshold: a fragment below it is not a source; nothing above it → «no sé». About one distinctive question term; tuned against the evaluation set |
| `Search:K1`, `Search:B` | 1.2, 0.75 | BM25 parameters |
| `Cors:Origins` | `http://localhost:5170` to `5173` | |
| `VITE_API_URL` (panel) | `http://localhost:5100/api/v1` | Base URL the panel calls; set it in `web/.env.local` or the shell before `npm run dev` |

## Evaluation

`cd api && dotnet run --project src/Eval -- [options]` runs `eval/questions.json` through the API services in process
and stores an evaluation run ([flows §5](flows.md#5-evaluation--rq-4-rq-10)). It uses the API configuration
(appsettings, user-secrets in Development, environment variables such as `ConnectionStrings__Default`).

| Option | Default | Notes |
|---|---|---|
| `--provider fake\|claude` | `Ai:Provider` | `claude` calls the API and costs money |
| `--limit N` | all | Only the first N questions |
| `--max-cost-usd D` | 5 | Stops before the next question once the run cost reaches D; the run stays unfinished and the exit code is 2 |
| `--questions PATH` | `eval/questions.json` | Relative to the repository root, found from the working folder |
| `--corpus PATH` | `corpus/` | Documents not yet `ready` are loaded before asking |
| `--environment NAME` | `DOTNET_ENVIRONMENT`, else `Development` | Which `appsettings.{environment}.json` and whether user-secrets are read |

Exit codes: 0 finished, 1 error (bad option, missing file, no database or owner), 2 cost cap, 3 cancelled.

## Checks

| What | Command |
|---|---|
| API build (warnings are errors) | `cd api && dotnet build -warnaserror` |
| API format | `cd api && dotnet format --verify-no-changes` |
| API tests | `cd api && dotnet test` |
| Panel lint | `cd web && npm run lint` |
| Panel types | `cd web && npm run typecheck` |
| Panel tests | `cd web && npm run test` |
| Panel, all of the above and the build | `cd web && npm run check` |
| **Everything, in one command** | `python scripts/check.py` (`--api-only`, `--web-only`) |
| The Claude Code guard hook | `python -m unittest discover -s .claude/hooks/tests` |

There is no hosted CI ([ADR 0008](decisions/0008-local-checks-instead-of-hosted-ci.md)): these run locally before a
push.

## Tests

```bash
cd api
dotnet test --solution Asistente.slnx                      # unit and integration tests
dotnet test --solution Asistente.slnx --filter-not-namespace Asistente.Api.Tests.Integration   # no database needed
dotnet test --solution Asistente.slnx --filter-method "*FakeAnswerModelTests*"                # one class
```

- **Unit tests** (`Search/`, `Ai/`, `Security/`, `Usage/`, `Infrastructure/`) need nothing running.
- **Integration tests** (`Integration/`) start the whole API in memory (`WebApplicationFactory`, environment
  `Testing`) with the fake provider, a random JWT signing key and no seeding on start, against a real SQL Server
  database. They share one API instance and run one class after the other (xUnit collection `database`); before
  each test every table is emptied and the three demo users are created again with a random password.
- **The database** comes from `ASISTENTE_TEST_DB` (a full connection string), by default
  `Server=localhost;Database=asistente_documental_test;Trusted_Connection=True;TrustServerCertificate=True`. The
  first run creates it and applies the migrations; later runs apply only new migrations.
- **The name guard:** the tests delete every row of the database they use, so before opening any connection they
  refuse (with an exception that says why) a database whose name does not start with `asistente_documental`, and
  `asistente_documental` itself, the development database. The SQL Server may host other projects' databases
  ([ADR 0007](decisions/0007-sql-server-with-a-database-name-guard.md)); the check runs again on the connection the
  API really uses, and `TestDatabaseGuardTests` shows it rejecting those names without a server.
- Tests never call the Claude API: the provider is replaced by the fake one even if `Ai__Provider` is set.
- `api/global.json` selects Microsoft.Testing.Platform: the .NET 10 SDK no longer runs xUnit v3 through VSTest, so
  `dotnet test` takes `--solution` and the xUnit filter options (`--filter-method`, `--filter-class`, ...).
- **Last full run (2026-12-14, Windows, SQL Server 2019, local):** API 176 tests, 175 passed; panel 79 tests, 78
  passed. The two failures were fixed (a test that read only the first streamed piece of the fake answer, and the SSE
  parser holding back an event whose blank line ended in a lone `\r`) and their classes were run again, green. Two
  tests added afterwards (an expired JWT is rejected, a valid one with the same claims is not) were run on their own,
  green. The guard hook's 8 tests: green.

## Migrations

Added one at a time with `dotnet ef migrations add <Name> -p src/Api -s src/Api -o Data/Migrations`. Migrations are
generated code: analyzers are switched off for that folder in `.editorconfig`.

## Conventions

- Conventional commits (`feat:`, `fix:`, `docs:`, `test:`, `chore:`), short and focused.
- Tests are written with the code and run before a push.
- LF line endings, no BOM.
