# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [0.1.0] - 2026-12-14

### Added

- API (.NET 10, EF Core 10, SQL Server): JWT sign-in with owner and staff roles, document upload and ingest
  (Markdown, text, PDF), our own BM25 search over an inverted index, conversations and answers streamed with
  server-sent events, citations validated against the fragments sent, «no sé» without calling the model when no
  source clears the threshold, usage and cost per answer, rate limit on asking.
- Answer providers behind `IAnswerModel`: a deterministic fake one (default) and Claude (`claude-opus-5-5`, document
  blocks with citations, cached system prompt, server-side fallbacks).
- AI safety: document text never in the system prompt, delimiter neutralisation, hidden-instruction detection shown
  as «Instrucción ignorada».
- Evaluation runner (`api/src/Eval`) with 30 questions and a spending cap; first result with Claude: 26/30.
- Panel (Vue 3): ask with citations and the cited passage, documents, cost and quality; Spanish and English, light
  and dark.
- Fictitious corpus of ten documents, docs (architecture, flows, API, database, evaluation, 8 ADRs, sketches),
  `CLAUDE.md` with reviewers, skills and a guard hook, and `scripts/check.py`.

### Fixed

- Cost stored as 0 for Claude answers: the SDK returned the model name in quotes and the price lookup missed. The
  evaluator now stops when a paid answer is priced at 0.

