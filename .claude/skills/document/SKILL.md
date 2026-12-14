---
name: document
description: Documents on both sides after a piece of work - the plan in progress (checks with their evidence, progress, next step) and this repository's docs (what was built, what it guarantees, what it does not, what was not verified) - and deletes what the change made false. Use when closing a task or phase, before handing off, or when a decision appears that the code alone does not explain.
---

# Document

Write what **cannot be read from the code**, and **delete what stopped being true**.

> The docs are not a commit log. They say why, what is guaranteed, what is not, and how to run it.

## Two sides, every time

| Side | Where | What |
|---|---|---|
| The plan | Outside the repository: board, phase files | Each finished check with its evidence, measured progress, the resume point |
| The repository | `docs/`, `CLAUDE.md`, `README.md`, `CHANGELOG.md` | How the system works now, its limits, what was **not** verified |

Plans, tasks and phases are never named in the repository: its docs describe the system, not how it was built.

## What goes where

| You did | It goes to |
|---|---|
| A new piece, or a piece that now guarantees something else | `docs/architecture.md`, in its section, with «guarantees» / «does not guarantee» / «not verified» |
| An endpoint, event, shape or error code | `docs/api.md` (before the code), and the client types |
| A table, column, index or migration | `docs/database.md` |
| A step-by-step behaviour a person follows | `docs/flows.md` |
| A command, port or configuration key | `docs/development.md` and the commands table in `CLAUDE.md` |
| A decision with alternatives | `docs/decisions/NNNN-title.md`, and its line in `docs/decisions/README.md` |
| A change in the prompt, citations or the «no sé» path | ADR 0003 or 0006 if a rule changed; `ai-safety-reviewer` first |
| Evaluation numbers | Only from a run, with date, provider, model and cost |
| A user-visible change | `CHANGELOG.md` under `[Unreleased]` |
| A trap that was expensive to find | A comment at the exact line and a sentence in the docs |

## Rules

1. **Evidence only.** «Works», «verified» or a number come from something run now, and say where (fake provider,
   Claude, local database).
2. **Updating means deleting too.** Search for every name, path, command, count and «not yet» the change touched.
3. **Say what was not verified**: tests written but not run, the Claude path when only the fake ran.
4. **A guard never seen failing is not a guard yet.**
5. **No residue**: test databases, temporary files and stray conversations are removed or named in the hand-off.
6. **Write for someone who arrives in six months** and never saw this conversation.

## Status marks (plan side)

✅ done, with evidence · 🔶 partial, says what is missing · ⏳ waiting on someone · ⬜ not started · 🚫 blocked, by
what · ~~struck~~ cancelled, with why.

## Hand-off

Both sides reported apart, the files touched and the ones read without changes, what was false and got fixed, what
is still pending (yours and the owner's), and one line on residue. Commit or push only when asked.
