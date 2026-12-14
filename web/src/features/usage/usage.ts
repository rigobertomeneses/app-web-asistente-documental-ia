import type { EvaluationResult, Locale, UsageByDay, UsageRecord } from '@/api/types'

// Pure rules of the cost and quality page: date ranges, chart scale, grouping and formats.

export const PERIODS = [7, 30, 90] as const
export type Period = (typeof PERIODS)[number]
export const DEFAULT_PERIOD: Period = 30

export interface DayRange {
  /** Both ends included, `YYYY-MM-DD` in UTC (the API counts whole UTC days). */
  from: string
  to: string
}

export interface DayPoint {
  day: string
  questions: number
  costUsd: number
}

const DAY_MS = 86_400_000

export function toDayKey(value: string | Date): string {
  if (typeof value === 'string') return value.slice(0, 10)
  return value.toISOString().slice(0, 10)
}

function dayKeyToDate(key: string): Date {
  return new Date(`${key}T00:00:00Z`)
}

export function parsePeriod(value: unknown): Period {
  const n = Number(value)
  return (PERIODS as readonly number[]).includes(n) ? (n as Period) : DEFAULT_PERIOD
}

/** The `days` whole UTC days ending today. */
export function rangeForPeriod(days: number, now: Date = new Date()): DayRange {
  const to = toDayKey(now)
  const from = toDayKey(new Date(dayKeyToDate(to).getTime() - (days - 1) * DAY_MS))
  return { from, to }
}

/** Every day of the range, in order; days the API left out (or sent twice) become 0 or are merged. */
export function fillDays(byDay: readonly UsageByDay[], range: DayRange): DayPoint[] {
  const found = new Map<string, DayPoint>()
  for (const entry of byDay) {
    const key = toDayKey(entry.day)
    const previous = found.get(key)
    found.set(key, {
      day: key,
      questions: (previous?.questions ?? 0) + entry.questions,
      costUsd: (previous?.costUsd ?? 0) + entry.costUsd,
    })
  }
  const days: DayPoint[] = []
  const last = dayKeyToDate(range.to).getTime()
  for (let time = dayKeyToDate(range.from).getTime(); time <= last; time += DAY_MS) {
    const key = toDayKey(new Date(time))
    days.push(found.get(key) ?? { day: key, questions: 0, costUsd: 0 })
  }
  return days
}

/** Monday to Friday inside the range (for «N por día hábil»). */
export function weekdaysIn(range: DayRange): number {
  let count = 0
  const last = dayKeyToDate(range.to).getTime()
  for (let time = dayKeyToDate(range.from).getTime(); time <= last; time += DAY_MS) {
    const weekday = new Date(time).getUTCDay()
    if (weekday !== 0 && weekday !== 6) count += 1
  }
  return count
}

/**
 * Axis ticks from 0 to a round top that covers `max`: steps of 1, 2 or 5 × 10^n, about `count`
 * steps. A max of 0 still gets an axis (0 to 1), so an empty period draws a flat chart, not NaN.
 */
export function niceTicks(max: number, count = 3): number[] {
  if (!(max > 0)) return [0, 1]
  const rough = max / count
  const magnitude = 10 ** Math.floor(Math.log10(rough))
  const normalized = rough / magnitude
  const step = (normalized <= 1 ? 1 : normalized <= 2 ? 2 : normalized <= 5 ? 5 : 10) * magnitude
  const ticks: number[] = []
  // Rounding keeps 0.30000000000000004 out of the labels.
  for (let value = 0; value < max + step / 2; value += step) ticks.push(Number(value.toFixed(10)))
  if (ticks[ticks.length - 1] < max) ticks.push(Number((ticks[ticks.length - 1] + step).toFixed(10)))
  return ticks
}

/** Which day indexes get an x-axis label: about one a week, and always the last day. */
export function labelIndexes(length: number): number[] {
  if (length <= 0) return []
  if (length <= 10) return Array.from({ length }, (_, i) => i)
  const every = length <= 45 ? 7 : 14
  const indexes: number[] = []
  for (let i = 0; i < length; i += every) indexes.push(i)
  const last = length - 1
  if (last - indexes[indexes.length - 1] < every / 2) indexes.pop()
  indexes.push(last)
  return indexes
}

export interface UserTotal {
  userName: string
  questions: number
  costUsd: number
}

/** Questions and cost per person, most questions first. */
export function totalsByUser(records: readonly UsageRecord[]): UserTotal[] {
  const byName = new Map<string, UserTotal>()
  for (const record of records) {
    const current = byName.get(record.userName) ?? { userName: record.userName, questions: 0, costUsd: 0 }
    current.questions += 1
    current.costUsd += record.costUsd
    byName.set(record.userName, current)
  }
  return [...byName.values()].sort((a, b) => b.questions - a.questions || a.userName.localeCompare(b.userName))
}

/** Distinct models in the records, most used first. */
export function modelsUsed(records: readonly UsageRecord[]): string[] {
  const counts = new Map<string, number>()
  for (const record of records) counts.set(record.model, (counts.get(record.model) ?? 0) + 1)
  return [...counts.entries()].sort((a, b) => b[1] - a[1]).map(([model]) => model)
}

/**
 * How a result is labelled. The API sends `passed`, `answeredNoSe`, the expected and the cited
 * documents, not the kind of question, so an injection case shows as a hit or a miss.
 */
export type ResultKind = 'hit' | 'noSe' | 'wrongSource' | 'noCitation' | 'shouldAbstain' | 'missedNoSe'

export function resultKind(result: EvaluationResult): ResultKind {
  if (result.passed) return result.answeredNoSe ? 'noSe' : 'hit'
  if (result.answeredNoSe) return 'missedNoSe'
  if (!result.expectedDocument) return 'shouldAbstain'
  return result.citedDocuments.length === 0 ? 'noCitation' : 'wrongSource'
}

/** Failed questions first, then the order of the set. */
export function sortResults(results: readonly EvaluationResult[]): EvaluationResult[] {
  return [...results].sort((a, b) => Number(a.passed) - Number(b.passed))
}

// ---- Formats ----

export function numberLocale(locale: Locale): string {
  return locale === 'en' ? 'en-US' : 'es-AR'
}

/** US$ 7,84 for totals; four decimals when the amount is under a dollar so small costs do not read as 0. */
export function formatUsd(value: number, locale: Locale, digits?: number): string {
  const fraction = digits ?? (value !== 0 && Math.abs(value) < 1 ? 4 : 2)
  const text = new Intl.NumberFormat(numberLocale(locale), { minimumFractionDigits: fraction, maximumFractionDigits: fraction }).format(value)
  return `US$ ${text}`
}

export function formatNumber(value: number, locale: Locale, maxDigits = 0): string {
  return new Intl.NumberFormat(numberLocale(locale), { maximumFractionDigits: maxDigits }).format(value)
}

export function formatPercent(rate: number, locale: Locale): string {
  return new Intl.NumberFormat(numberLocale(locale), { style: 'percent', maximumFractionDigits: 0 }).format(rate)
}

export function formatSeconds(ms: number, locale: Locale): string {
  return `${new Intl.NumberFormat(numberLocale(locale), { minimumFractionDigits: 1, maximumFractionDigits: 1 }).format(ms / 1000)} s`
}

/** 9/12 (Spanish) or 12/9 (English), in UTC like the API's days. */
export function formatShortDay(key: string, locale: Locale): string {
  return new Intl.DateTimeFormat(numberLocale(locale), { day: 'numeric', month: 'numeric', timeZone: 'UTC' }).format(dayKeyToDate(key))
}

/** «miércoles 9/12» or «Wednesday 12/9». */
export function formatLongDay(key: string, locale: Locale): string {
  const date = dayKeyToDate(key)
  const weekday = new Intl.DateTimeFormat(numberLocale(locale), { weekday: 'long', timeZone: 'UTC' }).format(date)
  return `${weekday} ${formatShortDay(key, locale)}`
}
