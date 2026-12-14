import { describe, expect, it } from 'vitest'
import {
  answerParagraphs,
  citationClipboardText,
  citationPosition,
  highlightPassages,
  numberSources,
  quoteRange,
  type ChatCitation,
} from '../citations'

function cite(partial: Partial<ChatCitation> & { quotedText: string }): ChatCitation {
  return {
    id: 1,
    chunkId: 10,
    documentId: 2,
    documentTitle: 'Política de honorarios y ajustes',
    page: 1,
    startIndex: null,
    endIndex: null,
    ...partial,
  }
}

describe('numberSources', () => {
  it('numbers distinct chunks from 1 in order of first citation', () => {
    const list = [cite({ id: 1, chunkId: 10, quotedText: 'a' }), cite({ id: 2, chunkId: 11, quotedText: 'b' }), cite({ id: 3, chunkId: 10, quotedText: 'c' })]
    const sources = numberSources(list)
    expect(sources.map((s) => s.number)).toEqual([1, 2])
    expect(sources[0].indexes).toEqual([0, 2])
  })

  it('tells apart citations whose chunk is gone by document and quote', () => {
    const list = [cite({ chunkId: null, quotedText: 'a' }), cite({ chunkId: null, quotedText: 'b' })]
    expect(numberSources(list)).toHaveLength(2)
  })
})

describe('citationPosition', () => {
  it('puts the chip after the quoted text and its closing quote mark', () => {
    const text = 'Según los documentos: «La consulta cuesta ARS 45.000.» Fin.'
    const at = citationPosition(text, cite({ quotedText: 'La consulta cuesta ARS 45.000.' }))
    expect(text.slice(0, at).endsWith('»')).toBe(true)
  })

  it('falls back to the stream offset, without trailing spaces, then to the end', () => {
    expect(citationPosition('Hola mundo ', cite({ quotedText: 'otra cosa', streamOffset: 11 }))).toBe(10)
    expect(citationPosition('Hola', cite({ quotedText: 'otra cosa' }))).toBe(4)
  })
})

describe('answerParagraphs', () => {
  it('splits paragraphs, reads bold and inserts chips once per source and place', () => {
    const text = '**No**, cuesta «ARS 45.000».\n\nSegundo párrafo.'
    const citations = [cite({ id: 1, quotedText: 'ARS 45.000' }), cite({ id: 2, quotedText: 'ARS 45.000' })]
    const paragraphs = answerParagraphs(text, citations)
    expect(paragraphs).toHaveLength(2)
    expect(paragraphs[0][0]).toEqual({ kind: 'text', text: 'No', bold: true })
    expect(paragraphs[0].filter((p) => p.kind === 'cite')).toHaveLength(1)
    expect(paragraphs[1]).toEqual([{ kind: 'text', text: 'Segundo párrafo.', bold: false }])
  })

  it('never drops a chip, even with no text', () => {
    const paragraphs = answerParagraphs('', [cite({ quotedText: 'x' })])
    expect(paragraphs[0]).toEqual([{ kind: 'cite', number: 1, index: 0 }])
  })
})

describe('highlight', () => {
  const chunk = 'La primera consulta no es sin cargo: cuesta ARS 45.000. Si contrata en 30 días se descuenta.'

  it('trusts the stored range when it matches the quote', () => {
    const quote = 'no es sin cargo: cuesta ARS 45.000.'
    const start = chunk.indexOf(quote)
    expect(quoteRange(chunk, cite({ quotedText: quote, startIndex: start, endIndex: start + quote.length }))).toEqual([
      start,
      start + quote.length,
    ])
  })

  it('searches the quote when the range is missing or wrong', () => {
    const quote = 'se descuenta'
    expect(quoteRange(chunk, cite({ quotedText: quote, startIndex: 0, endIndex: 3 }))).toEqual([
      chunk.indexOf(quote),
      chunk.indexOf(quote) + quote.length,
    ])
    expect(quoteRange(chunk, cite({ quotedText: 'no está' }))).toBeNull()
  })

  it('merges overlapping passages and keeps the whole text', () => {
    const runs = highlightPassages(chunk, [cite({ quotedText: 'cuesta ARS 45.000' }), cite({ quotedText: 'ARS 45.000.' })])
    expect(runs.map((r) => r.text).join('')).toBe(chunk)
    expect(runs.filter((r) => r.marked)).toEqual([{ text: 'cuesta ARS 45.000.', marked: true }])
  })
})

describe('citationClipboardText', () => {
  it('quotes the passage with its document and page', () => {
    expect(citationClipboardText(cite({ quotedText: ' Cuesta ARS 45.000. ' }), 'p. 1')).toBe(
      '«Cuesta ARS 45.000.» — Política de honorarios y ajustes, p. 1',
    )
  })
})
