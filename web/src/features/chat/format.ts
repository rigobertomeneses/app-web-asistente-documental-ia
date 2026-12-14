import type { Locale, Usage } from '@/api/types'

/** Number formats follow the panel language: Spanish as in Argentina (3.180 · 0,0124), English as in the US. */
export function numberLocale(locale: Locale): string {
  return locale === 'en' ? 'en-US' : 'es-AR'
}

export function formatInteger(value: number, locale: Locale): string {
  return new Intl.NumberFormat(numberLocale(locale), { maximumFractionDigits: 0 }).format(value)
}

/** Cost in US dollars with four decimals; a cost that rounds to zero but is not zero says so. */
export function formatCost(usd: number, locale: Locale): string {
  const format = new Intl.NumberFormat(numberLocale(locale), { minimumFractionDigits: 4, maximumFractionDigits: 4 })
  if (usd > 0 && usd < 0.0001) return `< US$ ${format.format(0.0001)}`
  return `US$ ${format.format(usd)}`
}

export function formatSeconds(ms: number, locale: Locale): string {
  const format = new Intl.NumberFormat(numberLocale(locale), { minimumFractionDigits: 1, maximumFractionDigits: 1 })
  return `${format.format(ms / 1000)} s`
}

export function formatScore(score: number, locale: Locale): string {
  return new Intl.NumberFormat(numberLocale(locale), { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(score)
}

/** Every token the answer used, cache reads and writes included (they are billed too). */
export function totalTokens(usage: Usage): number {
  return usage.inputTokens + usage.outputTokens + usage.cacheReadTokens + usage.cacheWriteTokens
}

export function formatTime(iso: string, locale: Locale): string {
  return new Intl.DateTimeFormat(numberLocale(locale), { hour: '2-digit', minute: '2-digit', hourCycle: locale === 'en' ? 'h12' : 'h23' }).format(new Date(iso))
}

export function formatShortDate(iso: string, locale: Locale): string {
  return new Intl.DateTimeFormat(numberLocale(locale), { day: '2-digit', month: '2-digit' }).format(new Date(iso))
}

export function isSameLocalDay(a: Date, b: Date): boolean {
  return a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate()
}
