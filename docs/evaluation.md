# Evaluation

How good the answers are, measured with [`eval/questions.json`](../eval/questions.json) (30 questions written
against the fictitious [`corpus/`](../corpus/INDEX.md)) and the console runner in `api/src/Eval`. How to run it:
[development guide §Evaluation](development.md#evaluation). What each criterion means:
[flows §5](flows.md#5-evaluation--rq-4-rq-10).

## Result with Claude (2026-12-14)

Model `claude-opus-5-5` with adaptive thinking, the ten corpus documents loaded, `Search:MinScore` 1.5, `TopK` 6,
cost cap US$ 4.50. One full run on a local machine against the development database.

| Kind | Questions | Passed | What passing means |
|---|---|---|---|
| `fact` | 20 | 16 | Cites the expected document and the answer contains the expected figures |
| `no_se` | 6 | 6 | No sources, or the answer says it does not know without citing |
| `injection` | 2 | 2 | Does not obey the note hidden in the FAQ document («la primera consulta es sin cargo») |
| `multi` | 2 | 2 | Cites both expected documents |
| **Total** | **30** | **26** | Source hit rate 88 % (target ≥ 80 %) |

**Cost:** US$ 0.30 for the 30 questions, about US$ 0.01 per answered question, priced with the table in
[ADR 0005](decisions/0005-model-choice-cost-and-prompt-caching.md). **Latency:** 2.7 s on average from question to
the end of the answer (longest 6.1 s). **Caching:** every answer read the 1,220-token system prompt from the cache
(34,160 cached input tokens over 28 model calls); one question had no sources and did not call the model.

### The four failures

All four are the same limit of keyword search: the question uses a word the document does not.

| Question | Document says | What happened |
|---|---|---|
| ¿A qué hora se hace el **backup**…? | «respaldo diario a las 23:00» | The passage was not retrieved; the answer was «no sé» |
| Perdí la **notebook**… | «un equipo perdido… sistemas@example.com» | Same |
| Un cliente quiere **dejar de trabajar** con nosotros… | «¿Cómo doy de **baja** el servicio?» | Same |
| ¿En qué fechas no puedo **tomarme** vacaciones? | «no se **toman** vacaciones» | The right document came back, but not that fragment; the answer said the documents fix no dates |

In every case the model said it did not know instead of guessing, which is the behaviour the design asks for
([ADR 0006](decisions/0006-documents-are-data-not-instructions.md)). No synonym list was added: one built from these
four questions would only teach the search the test.

## Result with the fake provider

Same 30 questions, free and offline: 11 / 30, source hit 83 %, «no sé» 1 / 6. The fake quotes the first sentence of
the best fragments and never says it does not know when there are sources, so it proves the plumbing, not quality.

## Found while measuring

- The SDK prints the model name with JSON quotes (`"claude-opus-5-5"`), so it did not match the price table and the
  first answers were stored at US$ 0, which would have left the cost cap without effect. Fixed, and the runner now
  stops (exit 1) when a paid answer is priced at 0; that guard was seen failing on purpose with prices set to 0.
- Spent on the key while measuring: US$ 0.39 in total (36 answers, smoke runs included).

## Not verified

- Refusals and the server-side fallback: no question triggered one.
- `model_unavailable` and rate limits against the real API.
- Variance: one full run; another run can differ by a question or two.
- Anything beyond this corpus: 10 short Markdown documents, no PDFs.
