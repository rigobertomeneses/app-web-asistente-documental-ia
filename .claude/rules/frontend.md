---
paths:
  - "web/**/*.{ts,vue,css,html}"
---

# Panel rules (loaded only when touching `web/`)

- Requests go through the typed client in `src/api/` (`endpoints.ts`, `http.ts`); its types follow `docs/api.md`.
  The answer stream is read with `postStream`, never `EventSource`.
- One folder per screen in `src/features/`; shared pieces in `src/components/`; shell, router, i18n and theme stay in
  their own folders.
- Every screen handles loading, empty and error states. Errors are shown by translating their `code`
  (`errorMessage()`), not by printing the server's message.
- Copy is Spanish by default with English as an option: shell strings in `src/i18n/locales/{es,en}.ts`, feature
  strings registered with `registerMessages(namespace, { es, en })`.
- Colors are tokens from `src/theme/tokens.css` exposed to Tailwind (`bg-surface`, `text-muted`, `bg-mark-soft`…),
  never raw values, so dark mode keeps working.
- Answers and document text are rendered as text, never with `v-html`.
- The role check in the panel is convenience; the API checks every permission again.
- After editing (from `web/`): `npx oxlint <files>` and `npm run typecheck`.
