import type { Citation } from '@/api/types'

/**
 * A citation as the panel keeps it. The stored citation outlives its chunk (deleting a document keeps the quoted
 * text), so the chunk id may be null. `streamOffset` is the answer length when the `citation` event arrived.
 */
export type ChatCitation = Omit<Citation, 'chunkId'> & { chunkId: number | null; streamOffset?: number }

/** One cited source of an answer: the chunk, or the document and quote when the chunk is gone. */
export function sourceKey(citation: ChatCitation): string {
  return citation.chunkId !== null ? `chunk:${citation.chunkId}` : `doc:${citation.documentId}:${citation.quotedText}`
}

export interface NumberedSource {
  number: number
  key: string
  /** First citation of this source, for its title and page. */
  citation: ChatCitation
  /** Indexes (in the answer's citation list) of every citation of this source. */
  indexes: number[]
}

/** Numbers the distinct sources of an answer from 1, in the order they were first cited. */
export function numberSources(citations: readonly ChatCitation[]): NumberedSource[] {
  const byKey = new Map<string, NumberedSource>()
  citations.forEach((citation, index) => {
    const key = sourceKey(citation)
    const found = byKey.get(key)
    if (found) found.indexes.push(index)
    else byKey.set(key, { number: byKey.size + 1, key, citation, indexes: [index] })
  })
  return [...byKey.values()]
}

const CLOSING_QUOTES = new Set(['»', '"', '”', "'"])

/**
 * Where the chip of a citation goes in the answer text. The contract does not say, so: right after the quoted text
 * when the answer contains it (a closing quote mark stays before the chip); otherwise where the stream was when the
 * citation arrived; otherwise at the end. The first rule gives the same place live and after a reload.
 */
export function citationPosition(text: string, citation: ChatCitation): number {
  const quote = citation.quotedText.trim()
  if (quote) {
    const at = text.indexOf(quote)
    if (at >= 0) {
      let end = at + quote.length
      if (CLOSING_QUOTES.has(text[end] ?? '')) end++
      return end
    }
  }
  if (citation.streamOffset !== undefined) {
    let position = Math.min(Math.max(citation.streamOffset, 0), text.length)
    while (position > 0 && /\s/.test(text[position - 1] ?? '')) position--
    return position
  }
  return text.length
}

export type AnswerPiece =
  | { kind: 'text'; text: string; bold: boolean }
  | { kind: 'cite'; number: number; index: number }
  | { kind: 'line' }

/**
 * Splits an answer into paragraphs of text runs and citation chips. Only `**bold**`, line breaks and blank lines
 * are read from the text; everything else is shown as written (no HTML is ever produced).
 */
export function answerParagraphs(text: string, citations: readonly ChatCitation[]): AnswerPiece[][] {
  const numbers = new Map(numberSources(citations).map((source) => [source.key, source.number]))
  const inserts = citations
    .map((citation, index) => ({
      position: citationPosition(text, citation),
      number: numbers.get(sourceKey(citation)) ?? 0,
      index,
    }))
    .sort((a, b) => a.position - b.position || a.number - b.number)
    .filter((item, i, all) => i === 0 || item.position !== all[i - 1].position || item.number !== all[i - 1].number)

  const paragraphs: AnswerPiece[][] = [[]]
  let current = paragraphs[0]
  let bold = false
  let buffer = ''
  let next = 0
  const flush = () => {
    if (buffer) current.push({ kind: 'text', text: buffer, bold })
    buffer = ''
  }

  for (let i = 0; i <= text.length; i++) {
    while (next < inserts.length && inserts[next].position <= i) {
      flush()
      current.push({ kind: 'cite', number: inserts[next].number, index: inserts[next].index })
      next++
    }
    if (i === text.length) break
    if (text.startsWith('**', i)) {
      flush()
      bold = !bold
      i++
      continue
    }
    if (text[i] === '\n') {
      flush()
      if (text[i + 1] === '\n') {
        while (text[i + 1] === '\n') i++
        current = []
        paragraphs.push(current)
      } else {
        current.push({ kind: 'line' })
      }
      continue
    }
    buffer += text[i]
  }
  flush()
  return paragraphs.filter((paragraph, i) => paragraph.length > 0 || i === 0)
}

export interface MarkedText {
  text: string
  marked: boolean
}

/** Range of a citation inside its chunk: the stored indexes when they match the quote, else the quote's first match. */
export function quoteRange(chunkText: string, citation: ChatCitation): [number, number] | null {
  const { startIndex: start, endIndex: end } = citation
  const inBounds = start != null && end != null && start >= 0 && end > start && end <= chunkText.length
  if (inBounds && chunkText.slice(start, end) === citation.quotedText) return [start, end]
  const quote = citation.quotedText.trim()
  if (quote) {
    const at = chunkText.indexOf(quote)
    if (at >= 0) return [at, at + quote.length]
  }
  return inBounds ? [start, end] : null
}

/** The chunk text cut into runs, with the cited passages marked (overlapping citations are merged). */
export function highlightPassages(chunkText: string, citations: readonly ChatCitation[]): MarkedText[] {
  const ranges = citations
    .map((citation) => quoteRange(chunkText, citation))
    .filter((range): range is [number, number] => range !== null)
    .sort((a, b) => a[0] - b[0])
  const merged: [number, number][] = []
  for (const range of ranges) {
    const last = merged[merged.length - 1]
    if (last && range[0] <= last[1]) last[1] = Math.max(last[1], range[1])
    else merged.push([range[0], range[1]])
  }
  const out: MarkedText[] = []
  let cursor = 0
  for (const [start, end] of merged) {
    if (start > cursor) out.push({ text: chunkText.slice(cursor, start), marked: false })
    out.push({ text: chunkText.slice(start, end), marked: true })
    cursor = end
  }
  if (cursor < chunkText.length) out.push({ text: chunkText.slice(cursor), marked: false })
  return out
}

/** Text put on the clipboard by «Copiar cita»: the quote, its document and page. */
export function citationClipboardText(citation: ChatCitation, pageLabel: string | null): string {
  const where = pageLabel ? `${citation.documentTitle}, ${pageLabel}` : citation.documentTitle
  return `«${citation.quotedText.replaceAll('**', '').trim()}» — ${where}`
}
