import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { configureHttp } from '@/api/http'
import type { Message } from '@/api/types'
import { useConversationsStore } from '@/features/conversations/store'
import { toChatMessages, useChatStore } from '../store'

function json(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })
}

function sse(events: [string, unknown][]): Response {
  const text = events.map(([event, data]) => `event: ${event}\ndata: ${JSON.stringify(data)}\n\n`).join('')
  return new Response(text, { status: 200, headers: { 'Content-Type': 'text/event-stream' } })
}

const conversation = { id: 7, title: 'Nueva conversación', createdAt: '2026-12-14T09:00:00Z', updatedAt: '2026-12-14T09:00:00Z' }
const usage = { inputTokens: 100, outputTokens: 20, cacheReadTokens: 0, cacheWriteTokens: 0, costUsd: 0.0012, latencyMs: 900, model: 'fake-model', provider: 'fake' }
const citation = { id: 1, chunkId: 10, documentId: 2, documentTitle: 'Política de honorarios', page: 1, quotedText: 'Cuesta ARS 45.000.', startIndex: 0, endIndex: 18 }

let fetchMock: ReturnType<typeof vi.fn<typeof fetch>>

beforeEach(() => {
  setActivePinia(createPinia())
  fetchMock = vi.fn<typeof fetch>()
  configureHttp({ baseUrl: 'http://api.test/api/v1', fetch: fetchMock, getToken: () => 'token', getLocale: () => 'es' })
})

function route(handler: (url: string, init?: RequestInit) => Response): void {
  fetchMock.mockImplementation(async (input, init) => handler(String(input), init))
}

describe('toChatMessages', () => {
  it('remembers the question each answer replies to', () => {
    const stored: Message[] = [
      { id: 1, role: 'user', text: '¿Cuánto cuesta?', createdAt: '2026-12-14T09:00:00Z', citations: [] },
      { id: 2, role: 'assistant', text: 'No sé.', stopReason: 'no_sources', createdAt: '2026-12-14T09:00:01Z', citations: [] },
    ]
    const messages = toChatMessages(stored)
    expect(messages[1].question).toBe('¿Cuánto cuesta?')
    expect(messages[1].stopReason).toBe('no_sources')
  })
})

describe('ask', () => {
  it('creates the conversation on the first question and reads the whole stream', async () => {
    route((url, init) => {
      if (url.endsWith('/conversations') && init?.method === 'POST') return json(201, conversation)
      if (url.endsWith('/conversations/7/ask'))
        return sse([
          ['start', { messageId: 12, questionId: 11 }],
          ['sources', { chunks: [{ chunkId: 10, documentId: 2, documentTitle: 'Política de honorarios', page: 1, score: 3.2 }] }],
          ['delta', { text: 'Según los documentos: «Cuesta ARS 45.000.» ' }],
          ['citation', citation],
          ['usage', usage],
          ['done', { messageId: 12, stopReason: 'completed' }],
        ])
      if (url.includes('/conversations?')) return json(200, { items: [conversation], page: 1, pageSize: 100, total: 1 })
      return json(404, { message: 'no', code: 'not_found' })
    })
    const chat = useChatStore()

    expect(await chat.ask('  ¿Cuánto cuesta la primera consulta?  ')).toBe(true)

    expect(chat.conversation?.id).toBe(7)
    const [question, answer] = chat.messages
    expect(question.id).toBe(11)
    expect(question.text).toBe('¿Cuánto cuesta la primera consulta?')
    expect(answer.id).toBe(12)
    expect(answer.citations).toHaveLength(1)
    expect(answer.sources).toHaveLength(1)
    expect(answer.usage?.costUsd).toBe(0.0012)
    expect(answer.stopReason).toBe('completed')
    expect(answer.streaming).toBe(false)
    expect(chat.streaming).toBe(false)
    expect(useConversationsStore().items.map((c) => c.id)).toContain(7)
  })

  it('gives the question back when the API rejects it before storing anything', async () => {
    route((url) => {
      if (url.endsWith('/conversations/7')) return json(200, { ...conversation, messages: [] })
      return json(409, { message: 'sin documentos', code: 'document_processing' })
    })
    const chat = useChatStore()
    await chat.open(7)

    await chat.ask('¿Hay algo?')

    expect(chat.messages).toHaveLength(0)
    expect(chat.draft).toBe('¿Hay algo?')
    expect((chat.composerError as { code: string }).code).toBe('document_processing')
  })

  it('keeps the stored question and marks the answer when the model fails mid-stream', async () => {
    route((url) => {
      if (url.endsWith('/conversations/7')) return json(200, { ...conversation, messages: [] })
      if (url.endsWith('/ask'))
        return sse([
          ['start', { messageId: 12, questionId: 11 }],
          ['sources', { chunks: [] }],
          ['error', { message: 'down', code: 'model_unavailable' }],
        ])
      return json(200, { items: [], page: 1, pageSize: 100, total: 0 })
    })
    const chat = useChatStore()
    await chat.open(7)

    await chat.ask('¿Algo?')

    expect(chat.messages).toHaveLength(2)
    expect((chat.messages[1].error as { code: string }).code).toBe('model_unavailable')
    expect(chat.composerError).toBeNull()
  })

  it('refuses empty and too long questions without calling the API', async () => {
    const chat = useChatStore()
    expect(await chat.ask('   ')).toBe(false)
    expect(await chat.ask('x'.repeat(1001))).toBe(false)
    expect(fetchMock).not.toHaveBeenCalled()
  })
})

describe('open', () => {
  it('does not reload the conversation already on screen', async () => {
    route(() => json(200, { ...conversation, messages: [] }))
    const chat = useChatStore()
    await chat.open(7)
    await chat.open(7)
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })
})
