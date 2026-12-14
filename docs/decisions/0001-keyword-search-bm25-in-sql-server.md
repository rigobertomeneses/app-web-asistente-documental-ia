# 0001. Keyword search with our own BM25 index in SQL Server tables

- Status: accepted (implemented; measured with one corpus document, threshold not yet tuned against the evaluation set)
- Date: 2026-12-14

## Context

Every answer has to come from fragments of the firm's documents, so the API needs a search step before the model is
called. The target is SQL Server 2019, which offers neither Full-Text Search on the development server (not installed)
nor a vector type (that arrived in SQL Server 2025). The model provider does not offer embeddings. The corpus is a
fictitious accounting firm with tens of short documents in Spanish.

## Decision

- Search is **BM25 computed by the API** over an inverted index kept in two ordinary tables, `terms` and
  `chunk_terms` ([database](../database.md#the-inverted-index-bm25)).
- Text is normalised in C#, the same way when indexing and when asking: lower case, accents removed, stop words
  dropped, simple Spanish suffix folding. The database collation is not relied on for search.
- Indexing happens once per document, inside one transaction, when it is uploaded (`IngestDocument`). A failure leaves
  the document `failed` and nothing from it indexed.
- A query loads the postings of the question's terms with one SQL query and scores them in C# (`k1 = 1.2`,
  `b = 0.75`). It returns the top `Search__TopK` chunks above `Search__MinScore`; nothing above the threshold means no
  sources and an «I don't know» answer ([ADR 0006](0006-documents-are-data-not-instructions.md)).
- The search sits behind `IRetriever`, so another engine can replace it without touching the use cases.

## Consequences

- Runs on any SQL Server 2019 or later, including Express and LocalDB, with no extra service or provider key.
- Every part of the ranking is visible and testable: a chunk ranks first because of numbers that can be printed.
- **It does not guarantee:** synonyms or paraphrases («honorarios» does not find «tarifa»); real stemming beyond the
  suffix folding; scores that compare across questions (the threshold is per query score, so it is tuned against the
  evaluation set, not derived); performance beyond tens of documents, since each query reads every posting of its
  terms.
- The threshold and the normaliser are design values: their effect on «I don't know» and on source hits is only known
  after the evaluation runs. See the README for the measured numbers.

## Alternatives considered

- **SQL Server Full-Text Search:** not installed on the target server, and asking whoever clones the repository to
  install it raises the bar to try it.
- **Embeddings from another provider plus vectors stored as JSON or binary:** a second paid key and a second vendor
  for a demo that has to run without any key; similarity would be computed in C# anyway.
- **Lucene.NET:** a mature engine, but its index lives in files beside the database, which complicates resets,
  tests and keeping several development databases side by side.
- **`LIKE '%term%'` queries:** no ranking, so there is no honest threshold for «I don't know».
