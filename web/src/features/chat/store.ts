import { defineStore } from 'pinia'
import { reactive, ref } from 'vue'
import { conversationsApi } from '@/api/endpoints'
import { ApiError, isApiError } from '@/api/errors'
import type { Citation, Conversation, Message, MessageRole, SourceChunk, StopReason, Usage } from '@/api/types'
import { useConversationsStore } from '@/features/conversations/store'
import type { ChatCitation } from './citations'

/** Same limit as the API (`question`, 1–1 000 characters). */
export const MAX_QUESTION_LENGTH = 1000

/** A message as the screen shows it: the stored one, or one being written by the stream. */
export interface ChatMessage {
  /** Stable key for v-for: the id when there is one, a local key while the stream has not given it yet. */
  key: string
  id: number | null
  role: MessageRole
  text: string
  createdAt: string
  stopReason: StopReason | null
  citations: ChatCitation[]
  usage: Usage | null
  /** Fragments the search sent to the model. Only known for answers streamed in this tab (not stored by the API). */
  sources: SourceChunk[] | null
  /** For an answer: the question it answers (what «Lo que busqué» shows). */
  question: string
  streaming: boolean
  /** Set when the stream failed after the question was stored. */
  error: unknown
}

let localKeys = 0

function toCitation(citation: Citation | (Omit<Citation, 'chunkId'> & { chunkId: number | null })): ChatCitation {
  return { ...citation, chunkId: citation.chunkId ?? null }
}

/** Stored messages → screen messages; each answer remembers the question before it. */
export function toChatMessages(messages: readonly Message[]): ChatMessage[] {
  let lastQuestion = ''
  return messages.map((message) => {
    if (message.role === 'user') lastQuestion = message.text
    return {
      key: `m${message.id}`,
      id: message.id,
      role: message.role,
      text: message.text,
      createdAt: message.createdAt,
      stopReason: message.stopReason ?? null,
      citations: (message.citations ?? []).map(toCitation),
      usage: message.usage ?? null,
      sources: null,
      question: message.role === 'assistant' ? lastQuestion : '',
      streaming: false,
      error: null,
    }
  })
}

function draftMessage(role: MessageRole, text: string, question = ''): ChatMessage {
  return {
    key: `local${++localKeys}`,
    id: null,
    role,
    text,
    createdAt: new Date().toISOString(),
    stopReason: null,
    citations: [],
    usage: null,
    sources: null,
    question,
    streaming: false,
    error: null,
  }
}

function isAbort(thrown: unknown, signal: AbortSignal): boolean {
  return signal.aborted || (isApiError(thrown) && thrown.code === 'aborted')
}

export const useChatStore = defineStore('chat', () => {
  const conversation = ref<Conversation | null>(null)
  const messages = ref<ChatMessage[]>([])
  const loading = ref(false)
  const loadError = ref<unknown>(null)
  const streaming = ref(false)
  /** A question that never reached the API (409, 422, 429, network): shown above the composer. */
  const composerError = ref<unknown>(null)
  const draft = ref('')
  let controller: AbortController | null = null
  let loadId = 0

  /** Shows a conversation, or the empty «new conversation» screen for null. */
  async function open(id: number | null): Promise<void> {
    // The conversation created by the first question is already on screen: the route only catches up.
    if (id !== null && conversation.value?.id === id) return
    stop()
    composerError.value = null
    const current = ++loadId
    if (id === null) {
      conversation.value = null
      messages.value = []
      loadError.value = null
      loading.value = false
      return
    }
    loading.value = true
    loadError.value = null
    try {
      const found = await conversationsApi.get(id)
      if (current !== loadId) return
      conversation.value = found
      messages.value = toChatMessages(found.messages ?? [])
    } catch (thrown) {
      if (current !== loadId) return
      conversation.value = null
      messages.value = []
      loadError.value = thrown
    } finally {
      if (current === loadId) loading.value = false
    }
  }

  /**
   * Sends a question and reads the answer stream. Creates the conversation on the first question.
   * Returns false when nothing was sent (empty, too long, already streaming or the conversation could not be created).
   */
  async function ask(raw: string): Promise<boolean> {
    const question = raw.trim()
    if (!question || question.length > MAX_QUESTION_LENGTH || streaming.value) return false
    composerError.value = null
    streaming.value = true
    const conversations = useConversationsStore()

    let target = conversation.value
    if (!target) {
      try {
        target = await conversationsApi.create()
        conversation.value = target
        loadError.value = null
        conversations.upsert(target)
      } catch (thrown) {
        composerError.value = thrown
        draft.value = question
        streaming.value = false
        return false
      }
    }

    const asked = reactive(draftMessage('user', question))
    const answer = reactive(draftMessage('assistant', '', question))
    answer.streaming = true
    messages.value.push(asked, answer)
    const own = new AbortController()
    controller = own
    let started = false
    let finished = false

    try {
      for await (const event of conversationsApi.ask(target.id, question, own.signal)) {
        switch (event.event) {
          case 'start':
            started = true
            asked.id = event.data.questionId
            answer.id = event.data.messageId
            break
          case 'sources':
            answer.sources = event.data.chunks
            break
          case 'delta':
            answer.text += event.data.text
            break
          case 'citation':
            answer.citations.push({ ...toCitation(event.data), streamOffset: answer.text.length })
            break
          case 'usage':
            answer.usage = event.data
            break
          case 'done':
            finished = true
            answer.stopReason = event.data.stopReason
            break
          case 'error':
            break // thrown right after by the client, handled below
        }
      }
      if (!finished) {
        if (own.signal.aborted) answer.stopReason = 'cancelled'
        else answer.error = new ApiError(0, 'network_error', 'The answer stream ended before «done».')
      }
    } catch (thrown) {
      if (isAbort(thrown, own.signal)) {
        answer.stopReason = answer.stopReason ?? 'cancelled'
      } else if (!started) {
        // Rejected before anything was stored (409, 422, 429, network): give the question back.
        messages.value = messages.value.filter((message) => message !== asked && message !== answer)
        if (conversation.value?.id === target.id) {
          composerError.value = thrown
          if (!draft.value) draft.value = question
        }
      } else {
        // The question is stored; the empty answer was deleted by the API (model_unavailable).
        answer.error = thrown
      }
    } finally {
      answer.streaming = false
      if (controller === own) controller = null
      streaming.value = false
    }

    // The first question names the conversation and every answer moves it to the top: refresh the list.
    if (started) conversations.load()
    return true
  }

  /** «Detener»: aborting the request is how the contract cancels; the API stores the partial answer. */
  function stop(): void {
    controller?.abort()
  }

  function reset(): void {
    stop()
    loadId++
    conversation.value = null
    messages.value = []
    loading.value = false
    loadError.value = null
    composerError.value = null
    draft.value = ''
  }

  return { conversation, messages, loading, loadError, streaming, composerError, draft, open, ask, stop, reset }
})
