import { describe, expect, it } from 'vitest'
import type { EvaluationResult, UsageRecord } from '@/api/types'
import { isUnfinished } from '../types'
import {
  fillDays,
  formatPercent,
  formatShortDay,
  formatUsd,
  labelIndexes,
  modelsUsed,
  niceTicks,
  parsePeriod,
  rangeForPeriod,
  resultKind,
  sortResults,
  totalsByUser,
  weekdaysIn,
} from '../usage'

function record(id: number, userName: string, costUsd: number, model = 'claude-opus-5-5'): UsageRecord {
  return {
    id,
    messageId: id,
    userName,
    model,
    provider: 'claude',
    inputTokens: 100,
    outputTokens: 20,
    cacheReadTokens: 0,
    cacheWriteTokens: 0,
    costUsd,
    latencyMs: 900,
    createdAt: '2026-12-14T10:00:00Z',
  }
}

function result(partial: Partial<EvaluationResult>): EvaluationResult {
  return {
    questionId: 'Q01',
    question: '¿Pregunta?',
    expectedDocument: '02-politica-de-honorarios.md',
    citedDocuments: [],
    answeredNoSe: false,
    passed: true,
    ...partial,
  }
}

describe('periods and ranges', () => {
  it('accepts only 7, 30 and 90 days', () => {
    expect(parsePeriod('7')).toBe(7)
    expect(parsePeriod('90')).toBe(90)
    expect(parsePeriod('15')).toBe(30)
    expect(parsePeriod(undefined)).toBe(30)
  })

  it('ends today in UTC and includes both ends', () => {
    expect(rangeForPeriod(30, new Date('2026-12-14T23:30:00Z'))).toEqual({ from: '2026-11-15', to: '2026-12-14' })
    expect(rangeForPeriod(1, new Date('2026-12-14T00:10:00Z'))).toEqual({ from: '2026-12-14', to: '2026-12-14' })
  })

  it('counts Monday to Friday', () => {
    // 2026-12-07 is a Monday; 7–13 is one full week.
    expect(weekdaysIn({ from: '2026-12-07', to: '2026-12-13' })).toBe(5)
    expect(weekdaysIn({ from: '2026-12-12', to: '2026-12-13' })).toBe(0)
  })
})

describe('fillDays', () => {
  it('puts every day of the range in order, missing days at 0', () => {
    const days = fillDays(
      [
        { day: '2026-12-14T00:00:00Z', questions: 3, costUsd: 0.03 },
        { day: '2026-12-12T00:00:00Z', questions: 1, costUsd: 0.01 },
      ],
      { from: '2026-12-11', to: '2026-12-14' },
    )
    expect(days.map((d) => d.day)).toEqual(['2026-12-11', '2026-12-12', '2026-12-13', '2026-12-14'])
    expect(days.map((d) => d.questions)).toEqual([0, 1, 0, 3])
  })

  it('ignores days outside the range', () => {
    const days = fillDays([{ day: '2026-11-01', questions: 9, costUsd: 1 }], { from: '2026-12-13', to: '2026-12-14' })
    expect(days.every((d) => d.questions === 0)).toBe(true)
  })
})

describe('niceTicks', () => {
  it('rounds the top to 1, 2 or 5 × 10^n', () => {
    expect(niceTicks(0.56)).toEqual([0, 0.2, 0.4, 0.6])
    expect(niceTicks(44)).toEqual([0, 20, 40, 60])
    expect(niceTicks(3)).toEqual([0, 1, 2, 3])
  })

  it('draws an axis when everything is 0', () => {
    expect(niceTicks(0)).toEqual([0, 1])
  })
})

describe('labelIndexes', () => {
  it('labels every day of a week and about weekly for a month, always the last day', () => {
    expect(labelIndexes(7)).toEqual([0, 1, 2, 3, 4, 5, 6])
    expect(labelIndexes(30)).toEqual([0, 7, 14, 21, 29])
    const ninety = labelIndexes(90)
    expect(ninety[0]).toBe(0)
    expect(ninety[ninety.length - 1]).toBe(89)
    expect(labelIndexes(0)).toEqual([])
  })
})

describe('totals', () => {
  it('groups by user, most questions first', () => {
    const totals = totalsByUser([record(1, 'Lucía Paz', 0.01), record(2, 'Martín Sosa', 0.02), record(3, 'Martín Sosa', 0.03)])
    expect(totals.map((u) => u.userName)).toEqual(['Martín Sosa', 'Lucía Paz'])
    expect(totals[0].questions).toBe(2)
    expect(totals[0].costUsd).toBeCloseTo(0.05)
  })

  it('lists models by use', () => {
    expect(modelsUsed([record(1, 'a', 0, 'fake'), record(2, 'a', 0, 'x'), record(3, 'a', 0, 'x')])).toEqual(['x', 'fake'])
  })
})

describe('evaluation results', () => {
  it('labels each result from passed, «no sé» and the citations', () => {
    expect(resultKind(result({ passed: true }))).toBe('hit')
    expect(resultKind(result({ passed: true, answeredNoSe: true, expectedDocument: null }))).toBe('noSe')
    expect(resultKind(result({ passed: false, citedDocuments: ['07-atencion-a-clientes.md'] }))).toBe('wrongSource')
    expect(resultKind(result({ passed: false }))).toBe('noCitation')
    expect(resultKind(result({ passed: false, expectedDocument: null, citedDocuments: ['x.md'] }))).toBe('shouldAbstain')
    expect(resultKind(result({ passed: false, answeredNoSe: true }))).toBe('missedNoSe')
  })

  it('shows failures first and keeps the set order otherwise', () => {
    const sorted = sortResults([
      result({ questionId: 'Q01' }),
      result({ questionId: 'Q02', passed: false }),
      result({ questionId: 'Q03' }),
    ])
    expect(sorted.map((r) => r.questionId)).toEqual(['Q02', 'Q01', 'Q03'])
  })

  it('treats a run without finishedAt as unfinished', () => {
    expect(isUnfinished({ finishedAt: null })).toBe(true)
    expect(isUnfinished({ finishedAt: '2026-12-14T10:00:00Z' })).toBe(false)
  })
})

describe('formats', () => {
  it('formats money, percent and days per language', () => {
    expect(formatUsd(7.84, 'es', 2)).toBe('US$ 7,84')
    expect(formatUsd(0.0128, 'en')).toBe('US$ 0.0128')
    expect(formatUsd(0, 'es')).toBe('US$ 0,00')
    expect(formatPercent(0.93, 'es')).toMatch(/^93\s?%$/)
    expect(formatShortDay('2026-12-09', 'es')).toBe('9/12')
    expect(formatShortDay('2026-12-09', 'en')).toBe('12/9')
  })
})
