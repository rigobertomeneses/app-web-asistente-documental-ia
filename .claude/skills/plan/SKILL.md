---
name: plan
description: Turns a request into a written, resumable plan before any code is touched - the request kept verbatim, decisions with their reasons, one file per phase with its footprint, checks and gates. Use when asked to "plan this" or "analyse first", for changes that cross the API and the panel, touch the prompt, the database schema or the model's cost, or will take more than one session.
---

# Plan

A plan keeps apart three things that tend to blur: **what was asked**, **what was decided**, and **what was built and
checked**. Writing a plan does not approve it, and approving it does not implement it.

## 0. Read the project first

`CLAUDE.md`, `.claude/rules/`, `docs/README.md` and the docs it points to for the area you touch
(`docs/api.md` for endpoints, `docs/database.md` for tables, ADRs 0003 and 0006 for anything near the prompt). Take
the real commands from `docs/development.md`; never invent a database name, a port or a script.

## 1. Size the plan by risk

| Level | When | What to write |
|---|---|---|
| Light | One module, reversible, no contract change | The request and a checklist in one file |
| Standard | API and panel, a contract or schema change, the prompt or retrieval | Request, plan, one file per phase, a validation table |
| Careful | Calls to a paid model, data migrations, anything published | All of the above plus an explicit gate per risky step |

## 2. Files

Plans live **outside this repository** (they hold progress and decisions in flight, not documentation). A suggested
layout:

```
<plans folder>/YYYY-MM-DD-<topic>/
├── 00-request.md     the request, verbatim; never edited, only appended
├── 01-plan.md        objective, scope in/out, assumptions, decisions (D-*), requirements (RQ-*), gates, risks, rollback, estimate
├── 02-progress.md    board: phase, status, % (checks done / total), dated log, resume point
├── 03-validation.md  what is measured per phase and what needs an explicit OK
└── phases/F<N>-<topic>.md   goal, footprint (touches / does not touch), checklist, done when
```

What the plan finds out about the system goes to `docs/` when it is built; the plan only links to it.

## 3. Rules

1. **Planning reads; it does not change anything.** Read code and docs, run `git status`/`git log`, read-only queries
   on an `asistente_documental*` database. No edits, migrations, commits or test runs.
2. **Evidence or it did not happen.** A status comes from a command and its output, not from memory.
3. **Gates are separate.** Implementing, migrating a database, calling Claude (it costs money), running the full
   suites, committing and pushing are each approved on their own.
4. **The smallest change that solves it**, following the closest module. Each phase says what it touches and what it
   must not touch.
5. **Contract first.** An endpoint or event change updates `docs/api.md` in the plan before code is written.
6. **Prompt and citations:** a phase that touches them ends with `ai-safety-reviewer`.
7. **Estimates as ranges** (best, likely, worst).
8. **Ask decisions, measure data** (see `ask-questions`).

## 4. Checks during the work

Format, build and types of touched files while working; tests are written with the code and the full suites run once
at the end (`docs/development.md` §Checks). Anything not run is recorded as **not run**, never as green. Evaluation
with Claude only with `--max-cost-usd` and the owner's OK (see `evaluate`).

## 5. Stop when

It is unclear which database a command hits · a secret shows up in a file or a log · a model call would run without
a cost cap · a flow that worked breaks · the API, the contract and the panel disagree.

## 6. Hand-off

The plan's path, the findings that change the decision, «plan written, nothing implemented», and one message the
owner can paste to approve the next step with its gates.
