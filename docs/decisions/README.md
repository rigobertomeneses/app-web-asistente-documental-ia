# Architecture decisions

One file per decision: context, what was decided, consequences (including what it does **not** guarantee) and the
alternatives that were discarded. Statuses say what is still design and what has been verified.

| # | Decision | Status |
|---|---|---|
| [0001](0001-keyword-search-bm25-in-sql-server.md) | Keyword search with our own BM25 index in SQL Server tables | accepted (implemented; threshold not tuned) |
| [0002](0002-answer-model-interface-and-fake-provider.md) | The answer model behind an interface, with a fake provider by default | accepted (implemented; Claude not called yet) |
| [0003](0003-citations-from-the-api-not-from-text.md) | Citations come from the API, and each one must point to a fragment we sent | accepted (SDK support verified by compiling; no real call yet) |
| [0004](0004-streaming-with-server-sent-events.md) | Answers stream with server-sent events; closing the connection cancels | accepted (implemented with the fake provider) |
| [0005](0005-model-choice-cost-and-prompt-caching.md) | Model choice, cost from configured prices, and a cached system prompt | accepted (cost not measured) |
| [0006](0006-documents-are-data-not-instructions.md) | Document text is data, not instructions, and «I don't know» is the default | accepted (built; not evaluated with Claude) |
| [0007](0007-sql-server-with-a-database-name-guard.md) | SQL Server, a declared collation, and a guard on database names | accepted (guard not seen failing) |
| [0008](0008-local-checks-instead-of-hosted-ci.md) | Local checks instead of a hosted pipeline | accepted (checks run; suites not run yet) |

Related: [API contract](../api.md) · [Database](../database.md) · [Flows](../flows.md).
