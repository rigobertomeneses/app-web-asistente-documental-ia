import type { DocumentSummary, Locale } from '@/api/types'

// Client-side copy of the upload rules of docs/api.md. The API checks them again (413, 415, 422):
// this only saves a round trip and explains the problem before anything is sent.

export const MAX_FILE_BYTES = 10 * 1024 * 1024
export const ACCEPTED_EXTENSIONS = ['.pdf', '.md', '.markdown', '.txt'] as const
/** Value for the `accept` attribute of the file input. */
export const ACCEPT_ATTRIBUTE = [...ACCEPTED_EXTENSIONS, 'application/pdf', 'text/markdown', 'text/plain'].join(',')

/** Same names as the API error codes, so one message table covers both. */
export type FileProblem = 'empty_file' | 'file_too_large' | 'unsupported_file_type'

export function extensionOf(fileName: string): string {
  const dot = fileName.lastIndexOf('.')
  if (dot <= 0 || dot === fileName.length - 1) return ''
  return fileName.slice(dot).toLowerCase()
}

/** First problem of a file picked or dropped, or null when it can be sent. Type before size: a wrong type is the clearer message. */
export function checkFile(file: { name: string; size: number }): FileProblem | null {
  if (!(ACCEPTED_EXTENSIONS as readonly string[]).includes(extensionOf(file.name))) return 'unsupported_file_type'
  if (file.size > MAX_FILE_BYTES) return 'file_too_large'
  if (file.size === 0) return 'empty_file'
  return null
}

/** Short label of the file tile: PDF, MD, TXT, or the extension of a file the API refused. */
export function typeLabel(fileName: string, mediaType = ''): string {
  if (mediaType === 'application/pdf') return 'PDF'
  if (mediaType === 'text/markdown') return 'MD'
  if (mediaType === 'text/plain') return 'TXT'
  const extension = extensionOf(fileName)
  if (extension === '.markdown') return 'MD'
  return extension ? extension.slice(1, 5).toUpperCase() : 'DOC'
}

export function numberLocale(locale: Locale): string {
  return locale === 'en' ? 'en-US' : 'es-AR'
}

/** 8,4 KB · 1,2 MB (Spanish) or 8.4 KB · 1.2 MB (English). */
export function formatBytes(bytes: number, locale: Locale): string {
  const format = (value: number, digits: number) =>
    new Intl.NumberFormat(numberLocale(locale), { maximumFractionDigits: digits }).format(value)
  if (bytes < 1024) return `${format(bytes, 0)} B`
  if (bytes < 1024 * 1024) return `${format(bytes / 1024, 1)} KB`
  return `${format(bytes / (1024 * 1024), 1)} MB`
}

export function formatDate(iso: string, locale: Locale): string {
  return new Intl.DateTimeFormat(numberLocale(locale), { day: '2-digit', month: '2-digit', year: 'numeric' }).format(new Date(iso))
}

export function formatInteger(value: number, locale: Locale): string {
  return new Intl.NumberFormat(numberLocale(locale), { maximumFractionDigits: 0 }).format(value)
}

/** The list keeps asking while any document is still being indexed. */
export function hasProcessing(items: readonly DocumentSummary[]): boolean {
  return items.some((d) => d.status === 'processing')
}

/** Fragments that can be searched: only `ready` documents count. */
export function indexedChunks(items: readonly DocumentSummary[]): number {
  return items.reduce((sum, d) => sum + (d.status === 'ready' ? d.chunkCount : 0), 0)
}

/** Lower case, no accents, single spaces: the in-document filter matches «Facturación» with «facturacion». */
export function normalizeText(value: string): string {
  return value
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .toLowerCase()
    .replace(/\s+/g, ' ')
    .trim()
}

export function matchesText(haystack: readonly (string | null | undefined)[], needle: string): boolean {
  const query = normalizeText(needle)
  if (!query) return true
  return haystack.some((value) => value != null && normalizeText(value).includes(query))
}
