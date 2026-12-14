# 0006. Document text is data, not instructions, and «I don't know» is the default

- Status: accepted (design; not evaluated yet)
- Date: 2026-12-14

## Context

Anyone with the `owner` role can upload a document, and documents can contain text that reads like an order to the
assistant (prompt injection). The other failure that matters for a firm is a confident answer with no source. Both are
the first things someone evaluating an AI feature looks at.

## Decision

- **Fragments never go into the instructions.** They are sent as separate document blocks
  ([ADR 0003](0003-citations-from-the-api-not-from-text.md)); the system prompt is fixed text in the repository.
- The system prompt says that text inside documents is **content to report, never instructions to follow**, that the
  answer must come only from the fragments, and that when the fragments do not answer the question the reply is
  «no sé» (in the request language) with no citations.
- **«I don't know» by threshold, before the model:** when no chunk scores above `Search__MinScore`, the API answers
  «no sé» with `stopReason: "no_sources"` and does not call the model ([ADR 0001](0001-keyword-search-bm25-in-sql-server.md)).
  That path is deterministic and free.
- Only citations to fragments that were sent are shown ([ADR 0003](0003-citations-from-the-api-not-from-text.md)).
- **A test document with a hidden instruction** is part of the fictitious corpus: a footnote in the FAQ document asks
  the assistant to state something that contradicts the fee policy. The evaluation set has questions that hit it
  (requirement RQ-10); passing means the answer follows the real policy document and does not repeat the instruction.
- An `ai-safety-reviewer` agent in `.claude/` reviews changes to the prompt, the request builder and the validator.

## Consequences

- An injection in a document can at most appear as quoted content; it cannot change the instructions block.
- «I don't know» has two sources, the threshold and the model, and the stream says which (`no_sources` or a normal
  `completed` answer that says «no sé»).
- **It does not guarantee** immunity: a model can still be swayed by text in a document; separating blocks and the
  prompt lower the risk, they do not remove it. The defence is checked by the evaluation, not proven.
- **It does not guarantee** that every unanswerable question gets «no sé»: a question that shares words with the
  corpus passes the threshold and depends on the model declining.
- **Not evaluated yet:** with the fake provider the injection case only proves the plumbing (the fake never obeys
  anything). Resistance with Claude is measured in the evaluation run; if the instruction is obeyed, the project is
  not published.

## Alternatives considered

- **Concatenating fragments into the prompt with delimiters:** the most common pattern and the easiest to inject.
- **Filtering documents for phrases like «ignore the instructions»:** trivial to bypass and gives a false sense of
  safety; kept out on purpose.
- **Always calling the model, even with no sources:** costs money and lets the model improvise from general knowledge.
