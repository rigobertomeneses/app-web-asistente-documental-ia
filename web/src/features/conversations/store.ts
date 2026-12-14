import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { conversationsApi } from '@/api/endpoints'
import type { Conversation } from '@/api/types'
import { filterConversations, groupConversations } from './grouping'

/** The list asks for one page of this size: the newest conversations of the signed-in person. */
export const HISTORY_PAGE_SIZE = 100

/** The signed-in person's conversations (the API only ever returns the caller's own). */
export const useConversationsStore = defineStore('conversations', () => {
  const items = ref<Conversation[]>([])
  const total = ref(0)
  const loading = ref(false)
  const loaded = ref(false)
  const error = ref<unknown>(null)
  const query = ref('')
  let requestId = 0

  const filtered = computed(() => filterConversations(items.value, query.value))
  const groups = computed(() => groupConversations(filtered.value))

  async function load(): Promise<void> {
    const id = ++requestId
    loading.value = true
    error.value = null
    try {
      const page = await conversationsApi.list({ page: 1, pageSize: HISTORY_PAGE_SIZE })
      if (id !== requestId) return
      items.value = page.items
      total.value = page.total
      loaded.value = true
    } catch (thrown) {
      if (id === requestId) error.value = thrown
    } finally {
      if (id === requestId) loading.value = false
    }
  }

  /** Adds a conversation created in this tab, or refreshes its title and date. */
  function upsert(conversation: Conversation): void {
    const { messages: _messages, ...summary } = conversation
    const index = items.value.findIndex((item) => item.id === summary.id)
    if (index >= 0) items.value.splice(index, 1, { ...items.value[index], ...summary })
    else {
      items.value.unshift(summary)
      total.value++
    }
  }

  async function remove(id: number): Promise<void> {
    await conversationsApi.remove(id)
    const before = items.value.length
    items.value = items.value.filter((item) => item.id !== id)
    if (items.value.length < before) total.value--
  }

  function find(id: number | null | undefined): Conversation | undefined {
    return id == null ? undefined : items.value.find((item) => item.id === id)
  }

  function reset(): void {
    requestId++
    items.value = []
    total.value = 0
    loading.value = false
    loaded.value = false
    error.value = null
    query.value = ''
  }

  return { items, total, loading, loaded, error, query, filtered, groups, load, upsert, remove, find, reset }
})
