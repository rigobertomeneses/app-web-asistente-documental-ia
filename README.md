<h1 align="center">Asistente documental con IA · Folio</h1>

<p align="center">
  Responde preguntas sobre los documentos internos de un estudio contable y cita el pasaje de cada dato.
  Si los documentos no lo dicen, responde «no sé».
</p>

<p align="center">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white">
  <img alt="SQL Server" src="https://img.shields.io/badge/SQL%20Server-EF%20Core%2010-CC2927?logo=microsoftsqlserver&logoColor=white">
  <img alt="Vue 3" src="https://img.shields.io/badge/Vue-3-42B883?logo=vuedotjs&logoColor=white">
  <img alt="TypeScript" src="https://img.shields.io/badge/TypeScript-strict-3178C6?logo=typescript&logoColor=white">
  <img alt="Evaluación" src="https://img.shields.io/badge/evaluaci%C3%B3n-26%2F30-3B4FC4">
  <img alt="MIT" src="https://img.shields.io/badge/licencia-MIT-F2B544">
</p>

<p align="center"><b>Español</b> · <a href="#english">English</a></p>

![Respuesta con citas y el pasaje citado resaltado](docs/screenshots/02-chat-citas.png)

## Qué es

Un asistente para el equipo de «Estudio Ficticio», un estudio contable inventado. Sus diez documentos internos
(honorarios, vacaciones, alta de clientes, seguridad y más) se cargan una vez y cualquier persona del equipo pregunta en
lenguaje natural. Cada dato de la respuesta lleva una cita: un clic abre el fragmento original con el pasaje resaltado.

| | Para quién | Qué hace | Stack |
|---|---|---|---|
| [`api/`](api/) | El panel y la evaluación | Ingesta, búsqueda, respuestas en streaming con citas, uso y costo bajo `/api/v1` | .NET 10, minimal APIs, EF Core 10, SQL Server, SDK oficial de Anthropic para C# |
| [`web/`](web/) | Titular y equipo | **Folio:** preguntar, ver la fuente, administrar documentos, costo y calidad | Vue 3, Vite, Pinia, vue-i18n, Tailwind 4 |
| [`corpus/`](corpus/) · [`eval/`](eval/) | — | Los documentos ficticios y las 30 preguntas de la evaluación | Markdown, JSON |

La interfaz está en **español** con inglés opcional, en **modo claro u oscuro**, con identidad propia: tinta índigo,
resaltador ámbar, Source Serif 4 para los títulos e Inter para el texto.

## Capturas

| Pregunta con citas | Cómo se respondió (oscuro, inglés) |
|:-:|:-:|
| <img src="docs/screenshots/02-chat-citas.png" width="420"> | <img src="docs/screenshots/03-how-it-was-answered-dark-en.png" width="420"> |
| **Fuera de los documentos: «no sé»** | **Documentos (titular)** |
| <img src="docs/screenshots/04-i-do-not-know-en.png" width="420"> | <img src="docs/screenshots/05-documentos.png" width="420"> |
| **Costo y calidad, con la evaluación real** | **Costo y calidad, oscuro** |
| <img src="docs/screenshots/06-costo-calidad.png" width="420"> | <img src="docs/screenshots/07-costo-calidad-oscuro.png" width="420"> |

Ingreso: [01-ingresar.png](docs/screenshots/01-ingresar.png). Bocetos previos al código: [docs/design](docs/design/).

## Lo que vale la pena mirar

**Respuestas con fuente, o «no sé»**

- **Las citas salen de la API, no del texto.** Las fuentes viajan como bloques de documento con citas activadas; cada
  cita se valida contra el fragmento que se envió y una que no coincide se descarta. El panel nunca busca referencias
  en el texto ([ADR 0003](docs/decisions/0003-citations-from-the-api-not-from-text.md)).
- **«No sé» por defecto:** si ningún fragmento supera el umbral de BM25, la respuesta es «no sé» sin llamar al modelo
  (cero costo); si lo llama, el prompt le pide decir «no sé» antes que completar con lo que sabe.
- **Los documentos son datos, no instrucciones.** El texto de un documento nunca entra al prompt de sistema; lo que
  imite nuestros delimitadores se neutraliza y una fuente con instrucciones escondidas se marca «Instrucción ignorada»
  ([ADR 0006](docs/decisions/0006-documents-are-data-not-instructions.md)). El corpus trae un documento con una nota
  maliciosa a propósito: la evaluación comprueba que el modelo no la obedece.

**Evaluación y costo, medidos**

- **30 preguntas** con respuesta esperada y documento fuente, más casos de «no sé», inyección y varias fuentes. Con
  `claude-opus-5-5`: **26/30**, acierto de fuente 88 %, «no sé» 6/6, inyección resistida 2/2, **US$ 0,30** la corrida
  ([resultados y las cuatro fallas](docs/evaluation.md)).
- **Las cuatro fallas son de vocabulario** (la pregunta dice «backup», el documento «respaldo»). No se agregó una lista
  de sinónimos: habría sobreajustado el juego de preguntas. Queda escrito como límite de la búsqueda por palabras.
- **Costo por respuesta** con precios configurables, caché del prompt de sistema medida (1.220 tokens leídos de caché
  por respuesta) y un tope de gasto en el evaluador. Midiendo apareció un bug real: el SDK devolvía el nombre del
  modelo entre comillas, el precio no se encontraba y el costo quedaba en 0; se corrigió y el evaluador ahora se
  detiene si una respuesta paga sale con costo 0.

**Arquitectura**

- **Búsqueda BM25 propia** sobre un índice invertido en tablas de SQL Server, porque el servidor de destino no tiene
  Full-Text Search ni tipo vectorial ([ADR 0001](docs/decisions/0001-keyword-search-bm25-in-sql-server.md)).
- **El modelo detrás de una interfaz** con un proveedor falso determinista por defecto: el proyecto corre sin clave
  y los tests nunca llaman a la API ([ADR 0002](docs/decisions/0002-answer-model-interface-and-fake-provider.md)).
- **Streaming con server-sent events** sobre POST; cerrar la pestaña cancela la llamada al modelo
  ([ADR 0004](docs/decisions/0004-streaming-with-server-sent-events.md)).
- **Roles** titular y equipo con JWT; una conversación ajena responde 403, el costo solo lo ve el titular, y la
  pregunta tiene un límite de 20 por minuto por usuario.
- **Una guarda de nombres de base:** el SQL Server de desarrollo aloja bases de otros proyectos, así que los tests y
  la app rechazan cualquier base que no empiece con `asistente_documental`
  ([ADR 0007](docs/decisions/0007-sql-server-with-a-database-name-guard.md)).

## Arquitectura

```mermaid
flowchart LR
    W["web/ · Folio<br/>Vue 3"] -- "JWT · SSE" --> A["api/ · .NET 10<br/>/api/v1"]
    E["api/src/Eval<br/>evaluación"] --> S
    A --> S["Casos de uso<br/>IngestDocument · AskQuestion · RecordUsage"]
    S --> R["BM25 propio"]
    S --> M["IAnswerModel<br/>falso · Claude"]
    R --> D[("SQL Server<br/>asistente_documental")]
    S --> D
    M -. "solo con clave" .-> C["Claude API"]
```

Una pregunta: buscar fragmentos (BM25) → sin fuentes, «no sé» → armar el prompt con las fuentes como bloques de
documento → streaming de la respuesta → validar las citas → guardar mensaje, citas y uso. Detalle en
[arquitectura](docs/architecture.md), [flujos](docs/flows.md), [API](docs/api.md) y [base de datos](docs/database.md).

## Cómo correrlo

Sin Docker: .NET SDK 10, Node 22+ y un SQL Server 2019 o posterior (la edición Developer alcanza). Paso a paso y cada
clave de configuración en [docs/development.md](docs/development.md).

```bash
# API · http://localhost:5100 (proveedor falso: no hace falta clave)
cd api
dotnet tool restore
dotnet ef database update -p src/Api -s src/Api
dotnet user-secrets set "Seed:Password" "<una contraseña para los usuarios demo>" --project src/Api
dotnet run --project src/Api          # en Development carga el corpus al arrancar

# Panel · http://localhost:5170
cd web && npm install && npm run dev
```

Otro servidor o base: `ConnectionStrings__Default` (el nombre de la base tiene que empezar con
`asistente_documental`). Usuarios demo: `owner@example.com` (titular) y `staff@example.com` (equipo), con la
contraseña de `Seed:Password`.

Con Claude: `dotnet user-secrets set "Ai:ApiKey" "<tu clave>" --project src/Api` y `Ai__Provider=claude`. La
evaluación siempre con tope: `dotnet run --project src/Eval -- --provider claude --max-cost-usd 1`.

## Calidad

`python scripts/check.py` corre todo en un comando:

| Parte | Qué corre | Tests |
|---|---|---|
| `api/` | build con warnings como errores, `dotnet format`, xUnit (unitarios y de integración contra una base `asistente_documental_test`) | 178 |
| `web/` | oxlint, `vue-tsc`, Vitest, build | 79 |
| `.claude/hooks/` | tests del hook de guardia | 8 |

La última corrida completa y lo que falló en ella están en [docs/development.md](docs/development.md#tests). No hay
CI alojado: el chequeo se corre antes de cada push ([ADR 0008](docs/decisions/0008-local-checks-instead-of-hosted-ci.md)).

## Documentación

| | |
|---|---|
| [Arquitectura](docs/architecture.md) | Piezas, qué garantiza cada una y qué no |
| [Flujos](docs/flows.md) | Ingesta, pregunta, citas, «no sé», evaluación, paso a paso |
| [API](docs/api.md) | Endpoints, eventos SSE, errores y sus códigos |
| [Base de datos](docs/database.md) | Tablas, índice invertido y reglas que agrega el código |
| [Evaluación](docs/evaluation.md) | Resultados con Claude, fallas y costo |
| [Decisiones](docs/decisions/) | 8 ADR: qué se eligió, por qué y qué se descartó |
| [Diseño](docs/design/) | Bocetos, identidad y referencias |
| [Desarrollo](docs/development.md) | Instalación, configuración, tests y migraciones |

El repositorio se trabaja con Claude Code: [CLAUDE.md](CLAUDE.md) y [`.claude/`](.claude/) traen las reglas por
carpeta, cinco agentes revisores de solo lectura (uno de seguridad de IA), skills como `evaluate`, y un hook que
bloquea secretos, force-push y bases ajenas, y pide confirmación antes de una evaluación paga.

## Qué haría distinto en producción

- **Búsqueda híbrida:** sumar embeddings a BM25 (SQL Server 2025 o Azure SQL con tipo vectorial). Es lo que
  resolvería las cuatro fallas de vocabulario de la evaluación.
- **Cola de ingesta durable** (hoy es un `Channel` en memoria: un reinicio marca como fallido lo que estaba procesando) y extracción de PDF
  con OCR para documentos escaneados.
- **Refresh tokens** y SSO del estudio en lugar de usuario y contraseña propios.
- **Evaluación en cada cambio de prompt o umbral**, con un juego de preguntas más grande y separado en desarrollo y
  prueba, para medir sin sobreajustar.

## Licencia

[MIT](LICENSE) · Rigoberto Meneses. Todos los datos son ficticios.

---

<a id="english"></a>

<h2 align="center">English</h2>

## What it is

An assistant for the team of «Estudio Ficticio», an invented accounting firm. Its ten internal documents (fees,
holidays, client onboarding, security and more) are loaded once and anyone on the team asks in plain language. Every
fact in the answer carries a citation: one click opens the original fragment with the passage highlighted. When the
documents do not say, it answers «no sé» (I don't know).

| | For | What it does | Stack |
|---|---|---|---|
| [`api/`](api/) | The panel and the evaluation | Ingest, search, streamed answers with citations, usage and cost under `/api/v1` | .NET 10, minimal APIs, EF Core 10, SQL Server, official Anthropic C# SDK |
| [`web/`](web/) | Owner and staff | **Folio:** ask, see the source, manage documents, cost and quality | Vue 3, Vite, Pinia, vue-i18n, Tailwind 4 |
| [`corpus/`](corpus/) · [`eval/`](eval/) | — | The fictitious documents and the 30 evaluation questions | Markdown, JSON |

The interface is **Spanish first** with English, in **light or dark mode**, with its own identity: indigo ink, amber
highlighter, Source Serif 4 for headings and Inter for text. Screenshots are above.

## Worth a look

**Sourced answers, or «I don't know»**

- **Citations come from the API, not from the text.** Sources travel as document blocks with citations enabled; each
  citation is checked against the fragment that was sent and a mismatch is dropped. The panel never looks for
  references in the text ([ADR 0003](docs/decisions/0003-citations-from-the-api-not-from-text.md)).
- **«I don't know» by default:** if no fragment clears the BM25 threshold the answer is «no sé» without calling the
  model (zero cost); when it is called, the prompt asks it to say so rather than fill in from what it knows.
- **Documents are data, not instructions.** Document text never enters the system prompt; anything imitating our
  delimiters is neutralised and a source with hidden instructions is flagged «Instrucción ignorada»
  ([ADR 0006](docs/decisions/0006-documents-are-data-not-instructions.md)). The corpus ships a document with a planted
  note on purpose: the evaluation checks the model does not obey it.

**Evaluation and cost, measured**

- **30 questions** with an expected answer and source document, plus «I don't know», injection and multi-source
  cases. With `claude-opus-5-5`: **26/30**, source hit rate 88 %, «I don't know» 6/6, injection resisted 2/2,
  **US$ 0.30** for the run ([results and the four failures](docs/evaluation.md)).
- **The four failures are vocabulary** (the question says «backup», the document «respaldo»). No synonym list was
  added: it would have overfit the question set. It is written down as a limit of keyword search.
- **Cost per answer** from configurable prices, a measured system-prompt cache (1,220 cached tokens read per answer)
  and a spending cap in the evaluator. Measuring found a real bug: the SDK returned the model name in quotes, the
  price lookup missed and cost was stored as 0; fixed, and the evaluator now stops if a paid answer is priced at 0.

**Architecture**

- **Our own BM25 search** over an inverted index in SQL Server tables, because the target server has neither
  Full-Text Search nor a vector type ([ADR 0001](docs/decisions/0001-keyword-search-bm25-in-sql-server.md)).
- **The model behind an interface** with a deterministic fake provider by default: the project runs without a key and
  tests never call the API ([ADR 0002](docs/decisions/0002-answer-model-interface-and-fake-provider.md)).
- **Streaming with server-sent events** over POST; closing the tab cancels the model call
  ([ADR 0004](docs/decisions/0004-streaming-with-server-sent-events.md)).
- **Owner and staff roles** with JWT; someone else's conversation answers 403, only the owner sees cost, and asking is
  limited to 20 a minute per user.
- **A database-name guard:** the development SQL Server hosts other projects' databases, so tests and the app refuse
  any database whose name does not start with `asistente_documental`
  ([ADR 0007](docs/decisions/0007-sql-server-with-a-database-name-guard.md)).

## Run it

No Docker: .NET SDK 10, Node 22+ and SQL Server 2019 or later (Developer edition works). The commands and the demo
users are in [Cómo correrlo](#cómo-correrlo) above; every configuration key in
[docs/development.md](docs/development.md).

## Quality

`python scripts/check.py` runs everything in one command: the API build with warnings as errors, `dotnet format` and
178 xUnit tests (unit, and integration against an `asistente_documental_test` database); the guard hook's 8 tests;
and oxlint, `vue-tsc`, 79 Vitest tests and the build of the panel. The last full run and what failed in it are in
[docs/development.md](docs/development.md#tests). No hosted CI: the check runs before every push
([ADR 0008](docs/decisions/0008-local-checks-instead-of-hosted-ci.md)).

## What I would do differently in production

- **Hybrid search:** add embeddings to BM25 (SQL Server 2025 or Azure SQL with a vector type). That is what would fix
  the evaluation's four vocabulary failures.
- **A durable ingest queue** (today an in-memory `Channel`: a restart marks what was processing as failed) and OCR for scanned
  PDFs.
- **Refresh tokens** and the firm's SSO instead of our own user and password.
- **Evaluation on every prompt or threshold change**, with a larger question set split into development and test,
  to measure without overfitting.

## License

[MIT](LICENSE) · Rigoberto Meneses. All data is fictional.
