# Design — Folio

Sketches of the panel, drawn before the code (HTML rendered to PNG at 1440×900, scale 1.5). Regenerate with
`python generar_bocetos.py <this folder>` and then Chrome headless (`--screenshot --window-size=1440,900`).

| Sketch | Screen | Shows |
|---|---|---|
| `folio-1-ingreso` | Sign-in | Scope line, demo accounts (no password in the repo), session length, language |
| `folio-2-chat-citas` | Chat with citations (staff, light) | Numbered citation chips, sources at the foot, cost and time per answer, «Cómo se respondió», feedback, streaming with «Detener», side panel with the highlighted passage and the ignored injected instruction |
| `folio-3-chat-oscuro` | Same, dark | Dark theme tokens |
| `folio-4-chat-no-se-en` | Chat in English | «I don't know» state: what was searched, closest match, model not called (cost 0) |
| `folio-5-documentos` | Documents (owner) | Upload drop zone, rules in view, ready / processing / failed with a concrete reason |
| `folio-6-detalle-documento` | Document detail | Chunks by heading and page, how often each one was cited |
| `folio-7-costo-y-calidad` | Cost and quality (owner) | KPIs, cost per day (one series, no legend, hover tooltip), per user, last evaluation run. Example numbers |

## Identity

Different from the first project (petrol green, sand, apricot, Plus Jakarta Sans):

| Token | Light | Dark | Use |
|---|---|---|---|
| Ink | `#1B2240` | `#E8EAF4` | Text, sign-in panel |
| Indigo | `#3C4BC5` | `#8E99FF` | Primary actions, chart bars, own messages |
| Highlighter | `#FFD45C` / `#FFF1C2` | `#F2C443` / 18 % | Citations and cited passages: the product's signature |
| Paper | `#F3F4F8` / `#FFFFFF` | `#0E1222` / `#161B30` | Background / surfaces |

Type: **Source Serif 4** for titles and quoted passages (documents read like documents), **Inter** for the interface.
Mark: a folded page with a highlighter stroke. The chart color passes the palette validator on white; the dark chart
color is chosen when the panel is built (it does not pass on the dark surface yet).

## Layout (different from the first project, not only the colors)

| | First project (bookings panel) | Folio |
|---|---|---|
| Sign-in | Split screen: colored panel with a claim on the left, form on the right | One sheet of paper centered on a ruled background, other sheets peeking behind; the claim lives on the sheet |
| Navigation | Left sidebar with sections and the user at the bottom | Dark top bar with tabs (amber underline), global search with `Ctrl K`, theme, language and user on the right |
| Second level | — | Only the chat has a left column, and it holds the conversation history, not the menu |

## References (pattern taken, not the brand)

From `references.md` of the discovery phase: NotebookLM and Glean (numbered citations and a side panel with the
passage), Microsoft 365 Copilot (preview of the cited passage), Guru and NotebookLM (an explicit «don't know» state),
Perplexity (scope stated up front), Claude Projects and ChatGPT (upload rules in view), Claude Console (usage and cost
by day), and the citations API documentation (citations as data, verified against the fragment).
