# 0008. Local checks instead of a hosted pipeline

- Status: accepted (`python scripts/check.py` runs every check in one command; run before the first push)
- Date: 2026-12-14

## Context

The tests need a SQL Server and the answer model can cost money, so a hosted runner would need a database service and
careful handling of a key that the project does not want to store anywhere. The repository has no deployment either.

## Decision

Every check runs locally with one command per app:

- `pwsh scripts/check.ps1` for `api/`: format verification, build, and `dotnet test` against
  `asistente_documental_test` ([ADR 0007](0007-sql-server-with-a-database-name-guard.md)).
- `npm run check` in `web/`: lint (oxlint), types (`vue-tsc`), unit tests (Vitest) and build.

Tests always use the fake provider ([ADR 0002](0002-answer-model-interface-and-fake-provider.md)); no check calls a
paid API. Nothing is pushed unless both commands are green. There is no `.github/workflows/`.

## Consequences

- No status badge, and green depends on whoever ran the commands; the development guide says how.
- No provider key in any CI secret store.
- **It does not guarantee** that every commit was checked: it is a rule, not an enforced gate.
- Adding a hosted pipeline later means calling the same two commands with a SQL Server service.

## Alternatives considered

- **GitHub Actions with a SQL Server service container:** possible, but adds containers and a runner setup the project
  does not otherwise need.
- **Tests on SQLite in CI and SQL Server locally:** two engines, two behaviours; a green run would not mean much.
