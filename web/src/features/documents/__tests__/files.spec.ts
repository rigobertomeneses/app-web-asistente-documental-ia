import { describe, expect, it } from 'vitest'
import type { DocumentSummary } from '@/api/types'
import {
  checkFile,
  extensionOf,
  formatBytes,
  hasProcessing,
  indexedChunks,
  matchesText,
  MAX_FILE_BYTES,
  typeLabel,
} from '../files'

function doc(id: number, status: DocumentSummary['status'], chunkCount = 0): DocumentSummary {
  return {
    id,
    title: `Documento ${id}`,
    fileName: `doc-${id}.md`,
    mediaType: 'text/markdown',
    status,
    pageCount: 1,
    chunkCount,
    uploadedBy: 'Owner Demo',
    uploadedAt: '2026-12-14T09:30:00Z',
  }
}

describe('extensionOf', () => {
  it('lower-cases the last extension and ignores dot files and trailing dots', () => {
    expect(extensionOf('Politica.MD')).toBe('.md')
    expect(extensionOf('cierre.mensual.pdf')).toBe('.pdf')
    expect(extensionOf('.gitignore')).toBe('')
    expect(extensionOf('sin-extension')).toBe('')
    expect(extensionOf('raro.')).toBe('')
  })
})

describe('checkFile', () => {
  it('accepts PDF, Markdown and text up to 10 MB', () => {
    expect(checkFile({ name: 'a.pdf', size: 1 })).toBeNull()
    expect(checkFile({ name: 'a.md', size: 1 })).toBeNull()
    expect(checkFile({ name: 'a.markdown', size: 1 })).toBeNull()
    expect(checkFile({ name: 'a.TXT', size: MAX_FILE_BYTES })).toBeNull()
  })

  it('rejects other types before looking at the size', () => {
    expect(checkFile({ name: 'escaneo.tiff', size: MAX_FILE_BYTES + 1 })).toBe('unsupported_file_type')
    expect(checkFile({ name: 'planilla.xlsx', size: 10 })).toBe('unsupported_file_type')
  })

  it('rejects files over 10 MB and empty files', () => {
    expect(checkFile({ name: 'grande.pdf', size: MAX_FILE_BYTES + 1 })).toBe('file_too_large')
    expect(checkFile({ name: 'vacio.txt', size: 0 })).toBe('empty_file')
  })
})

describe('typeLabel', () => {
  it('prefers the stored media type and falls back to the extension', () => {
    expect(typeLabel('x.bin', 'application/pdf')).toBe('PDF')
    expect(typeLabel('notas.markdown')).toBe('MD')
    expect(typeLabel('escaneo.tiff')).toBe('TIFF')
    expect(typeLabel('sin-extension')).toBe('DOC')
  })
})

describe('formatBytes', () => {
  it('uses the decimal separator of the language', () => {
    expect(formatBytes(8602, 'es')).toBe('8,4 KB')
    expect(formatBytes(8602, 'en')).toBe('8.4 KB')
    expect(formatBytes(512, 'es')).toBe('512 B')
    expect(formatBytes(3 * 1024 * 1024, 'en')).toBe('3 MB')
  })
})

describe('list helpers', () => {
  it('keeps polling only while something is processing', () => {
    expect(hasProcessing([doc(1, 'ready'), doc(2, 'failed')])).toBe(false)
    expect(hasProcessing([doc(1, 'ready'), doc(2, 'processing')])).toBe(true)
  })

  it('counts fragments of ready documents only', () => {
    expect(indexedChunks([doc(1, 'ready', 9), doc(2, 'processing', 4), doc(3, 'ready', 2)])).toBe(11)
  })
})

describe('matchesText', () => {
  it('ignores case, accents and extra spaces', () => {
    expect(matchesText(['6. Facturación, vencimiento y mora'], 'FACTURACION')).toBe(true)
    expect(matchesText([null, 'Recargo del 3 %  por mes'], 'recargo del 3 % por')).toBe(true)
    expect(matchesText(['Ajustes'], 'mora')).toBe(false)
    expect(matchesText(['Ajustes'], '   ')).toBe(true)
  })
})
