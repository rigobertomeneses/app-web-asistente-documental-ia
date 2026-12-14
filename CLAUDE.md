# CLAUDE.md

Guidance for Claude Code in this repository.

## Project

<!-- one paragraph: what it is and who uses it -->

## Stack and commands

| Task | Command |
|---|---|
| Install | |
| Run | |
| Lint | |
| Types | |
| Tests | |

## Rules

- Follow the existing module pattern before writing something new; no drive-by refactors.
- Tests are written with the code. During a plan, run only lint and type checks on touched files; the full test
  suite runs once at the end and on CI.
- No real customer data, credentials or `.env` files in the repository. Example data uses `example.com`.
- Commit messages: conventional commits, short and focused. Do not add AI attribution trailers.
- Document decisions that are hard to reverse in `docs/decisions/` (ADR).

## Agents and skills

See `.claude/agents/` and `.claude/skills/`. Reviewers are read-only: they report, they do not edit.
