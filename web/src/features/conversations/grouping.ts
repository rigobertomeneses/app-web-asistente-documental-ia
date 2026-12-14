import type { Conversation } from '@/api/types'

export type ConversationGroupKey = 'today' | 'week' | 'older'

export interface ConversationGroup {
  key: ConversationGroupKey
  items: Conversation[]
}

const DAY_MS = 24 * 60 * 60 * 1000

function startOfLocalDay(date: Date): number {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate()).getTime()
}

/** «Hoy» is the local calendar day; «Esta semana» the six days before it; the rest is older. */
export function groupKey(updatedAt: string, now: Date): ConversationGroupKey {
  const time = Date.parse(updatedAt)
  const today = startOfLocalDay(now)
  if (Number.isNaN(time) || time >= today) return 'today'
  if (time >= today - 6 * DAY_MS) return 'week'
  return 'older'
}

/** Newest first, in the three groups of the design; empty groups are left out. */
export function groupConversations(items: readonly Conversation[], now: Date = new Date()): ConversationGroup[] {
  const sorted = [...items].sort((a, b) => Date.parse(b.updatedAt) - Date.parse(a.updatedAt))
  const groups: ConversationGroup[] = [
    { key: 'today', items: [] },
    { key: 'week', items: [] },
    { key: 'older', items: [] },
  ]
  for (const item of sorted) {
    const key = groupKey(item.updatedAt, now)
    groups.find((group) => group.key === key)?.items.push(item)
  }
  return groups.filter((group) => group.items.length > 0)
}

/** Lower case without accents, so «Pagina» finds «Página». */
export function normalizeForSearch(value: string): string {
  return value.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase().trim()
}

export function filterConversations(items: readonly Conversation[], query: string): Conversation[] {
  const needle = normalizeForSearch(query)
  if (!needle) return [...items]
  return items.filter((item) => normalizeForSearch(item.title).includes(needle))
}
