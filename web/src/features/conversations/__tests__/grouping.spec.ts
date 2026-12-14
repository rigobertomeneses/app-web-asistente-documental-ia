import { describe, expect, it } from 'vitest'
import type { Conversation } from '@/api/types'
import { filterConversations, groupConversations, groupKey } from '../grouping'

const NOW = new Date(2026, 11, 14, 12, 0, 0) // local time

function conversation(id: number, title: string, updatedAt: Date): Conversation {
  return { id, title, createdAt: updatedAt.toISOString(), updatedAt: updatedAt.toISOString() }
}

describe('groupKey', () => {
  it('splits today, the six days before and older', () => {
    expect(groupKey(new Date(2026, 11, 14, 0, 5).toISOString(), NOW)).toBe('today')
    expect(groupKey(new Date(2026, 11, 13, 23, 59).toISOString(), NOW)).toBe('week')
    expect(groupKey(new Date(2026, 11, 8, 0, 0).toISOString(), NOW)).toBe('week')
    expect(groupKey(new Date(2026, 11, 7, 23, 59).toISOString(), NOW)).toBe('older')
  })
})

describe('groupConversations', () => {
  it('sorts newest first and leaves out empty groups', () => {
    const groups = groupConversations(
      [
        conversation(1, 'Vieja', new Date(2026, 10, 1)),
        conversation(2, 'Hoy temprano', new Date(2026, 11, 14, 9)),
        conversation(3, 'Hoy tarde', new Date(2026, 11, 14, 11)),
      ],
      NOW,
    )
    expect(groups.map((g) => g.key)).toEqual(['today', 'older'])
    expect(groups[0].items.map((c) => c.id)).toEqual([3, 2])
  })
})

describe('filterConversations', () => {
  const items = [conversation(1, 'Recargo por mora del abono', NOW), conversation(2, '¿La primera consulta tiene costo?', NOW)]

  it('ignores case and accents', () => {
    expect(filterConversations(items, 'MORA').map((c) => c.id)).toEqual([1])
    expect(filterConversations(items, 'consulta tiene costo').map((c) => c.id)).toEqual([2])
    expect(filterConversations(items, 'recargo').length).toBe(1)
  })

  it('returns everything for an empty query', () => {
    expect(filterConversations(items, '  ')).toHaveLength(2)
  })
})
