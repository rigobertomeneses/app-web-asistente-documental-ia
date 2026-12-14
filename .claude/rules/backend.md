---
paths:
  - "api/**/*.cs"
  - "api/**/*.csproj"
  - "api/**/appsettings*.json"
---

# API rules (loaded only when touching `api/`)

- Follow the closest feature folder: one `Add*()` and one `Map*()` per module, the business step in `UseCases/`,
  endpoints that only validate, authorise and shape the output.
- Modules talk through the interfaces in `Contracts/Contracts.cs`; do not reach into another module's internals.
- Every endpoint requires a signed-in user unless `docs/api.md` says otherwise; owner-only ones use the `owner-only`
  policy; a conversation is read or asked in only by its creator (the `owner` role does not bypass it).
- Errors go through `ApiErrors` with a stable `code` listed in `docs/api.md`. No stack trace or exception message
  reaches the client.
- Anything that builds the prompt, handles citations or reads document text: documents are data, not instructions
  (ADR 0006). Run `ai-safety-reviewer` on the change.
- Never log the model key, a full prompt or a full document. Configuration that carries a secret is read, not printed.
- `TimeProvider` for the clock, `CancellationToken` passed down, `ConfigureAwait(false)` as the existing code does.
- Migrations: `dotnet ef migrations add <Name> -p src/Api -s src/Api -o Data/Migrations`, one at a time; never edit
  one that was released. Update `docs/database.md`.
- Only databases whose name starts with `asistente_documental`.
- After editing (from `api/`): `dotnet format --verify-no-changes` and `dotnet build -warnaserror`. Tests go in
  `tests/Api.Tests/<Module>/`, written with the code.
