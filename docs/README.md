# Documentation

What each document covers and who it is for. The project overview and how to try it are in the
[README](../README.md); guidance for Claude Code is in [CLAUDE.md](../CLAUDE.md).

| Document | What it covers | Read it if you |
|---|---|---|
| [architecture.md](architecture.md) | The pieces of the API and the panel, how they connect, and for each one what it guarantees, what it does not and what was not verified | Want to understand or change the code |
| [api.md](api.md) | The contract: endpoints, roles, request and response shapes, error codes and the events of the answer stream | Build a client, or change an endpoint (this file changes first) |
| [database.md](database.md) | Tables, relations, indexes, the BM25 inverted index and the development seed data | Touch the data model, a migration or a query |
| [flows.md](flows.md) | Step by step: sign-in, uploading a document, asking a question, the cost panel and the evaluation run | Want to know what happens, in order, in each path a person takes |
| [evaluation.md](evaluation.md) | The measured quality and cost with Claude, the failures and why, and what was not verified | Want the numbers behind «cites its sources» before trusting it |
| [development.md](development.md) | Requirements, running it locally, every configuration key, the evaluation runner's options and the checks | Run it, configure it or check a change before a push |
| [decisions/](decisions/README.md) | Architecture decision records: context, decision, consequences and discarded alternatives | Ask «why is it done this way?» before changing it |
| [design/](design/README.md) | The panel's sketches, drawn before the code, and its visual identity | Change how a screen looks |

The rules for AI safety (documents as data, validated citations, «no sé» without sources) are in
[ADR 0003](decisions/0003-citations-from-the-api-not-from-text.md) and
[ADR 0006](decisions/0006-documents-are-data-not-instructions.md).
