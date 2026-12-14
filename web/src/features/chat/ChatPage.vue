<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { documentsApi } from '@/api/endpoints'
import type { Locale } from '@/api/types'
import { AppIcon, AppSkeleton, EmptyState, ErrorState } from '@/components'
import { useAuthStore } from '@/features/auth/store'
import ConversationSidebar from '@/features/conversations/ConversationSidebar.vue'
import { useConversationsStore } from '@/features/conversations/store'
import { numberSources, sourceKey } from './citations'
import AnswerCard from './components/AnswerCard.vue'
import ChatComposer from './components/ChatComposer.vue'
import CitationPanel from './components/CitationPanel.vue'
import { formatShortDate, formatTime, isSameLocalDay } from './format'
import './i18n'
import { useChatStore } from './store'

const props = defineProps<{ id?: number }>()

const { t, locale } = useI18n()
const lang = computed(() => locale.value as Locale)
const router = useRouter()
const auth = useAuthStore()
const chat = useChatStore()
const conversations = useConversationsStore()

const readyDocuments = ref<number | null>(null)
const historyOpen = ref(false)
const scroller = ref<HTMLElement | null>(null)
const composer = ref<{ focus: () => void } | null>(null)

// ---- Conversation shown ----

watch(
  () => props.id ?? null,
  (id) => {
    selected.value = null
    historyOpen.value = false
    chat.open(id)
  },
)

// The first question creates the conversation: put its id in the address without reloading it.
watch(
  () => chat.conversation?.id ?? null,
  (id) => {
    if (id !== null && id !== (props.id ?? null)) router.replace({ name: 'conversation', params: { id } })
  },
)

// Another person signs in on this tab: nothing of the previous one stays on screen.
watch(
  () => auth.user?.id ?? null,
  (now, before) => {
    if (now === before) return
    chat.reset()
    conversations.reset()
    if (now !== null) conversations.load()
  },
)

async function loadReadyCount(): Promise<void> {
  try {
    const page = await documentsApi.list({ status: 'ready', page: 1, pageSize: 1 })
    readyDocuments.value = page.total
  } catch {
    readyDocuments.value = null
  }
}

onMounted(() => {
  chat.open(props.id ?? null)
  loadReadyCount()
  window.addEventListener('keydown', onKeydown)
})
onBeforeUnmount(() => {
  window.removeEventListener('keydown', onKeydown)
  chat.stop()
})

const title = computed(() => {
  const id = chat.conversation?.id
  return conversations.find(id)?.title ?? chat.conversation?.title ?? ''
})

const subtitle = computed(() => {
  const created = chat.conversation?.createdAt
  if (!created) return ''
  const time = formatTime(created, lang.value)
  const started = isSameLocalDay(new Date(created), new Date())
    ? t('chat.startedToday', { time })
    : t('chat.startedOn', { date: formatShortDate(created, lang.value), time })
  return `${t('chat.messages', chat.messages.length)} · ${started}`
})

// ---- Sending ----

async function send(): Promise<void> {
  const question = chat.draft
  chat.draft = ''
  await chat.ask(question)
  composer.value?.focus()
}

function retry(question: string): void {
  if (chat.streaming) return
  chat.ask(question)
}

// ---- Citation side panel ----

const selected = ref<{ messageKey: string; index: number } | null>(null)

const selectedView = computed(() => {
  const value = selected.value
  if (!value) return null
  const message = chat.messages.find((m) => m.key === value.messageKey)
  const citation = message?.citations[value.index]
  if (!message || !citation) return null
  const key = sourceKey(citation)
  const source = numberSources(message.citations).find((s) => s.key === key)
  return {
    messageKey: message.key,
    citation,
    number: source?.number ?? 1,
    related: message.citations.filter((c) => sourceKey(c) === key),
  }
})

function openCitation(messageKey: string, index: number): void {
  selected.value = { messageKey, index }
}

function onKeydown(event: KeyboardEvent): void {
  if (event.key !== 'Escape') return
  if (selected.value) selected.value = null
  else historyOpen.value = false
}

// ---- Scroll: follow the answer while it is written, unless the person scrolled up ----

const stickToBottom = ref(true)
function onScroll(): void {
  const el = scroller.value
  if (!el) return
  stickToBottom.value = el.scrollHeight - el.scrollTop - el.clientHeight < 80
}
watch(
  () => [chat.messages.length, chat.messages[chat.messages.length - 1]?.text.length, chat.loading],
  async ([count], before) => {
    const added = Array.isArray(before) && count !== before[0]
    if (!stickToBottom.value && !added) return
    await nextTick()
    const el = scroller.value
    if (el) el.scrollTop = el.scrollHeight
  },
)
</script>

<template>
  <div class="chat-layout" :class="{ 'with-panel': selectedView }">
    <!-- History: a column on wide screens, a drawer on narrow ones -->
    <div class="history" :class="{ open: historyOpen }">
      <ConversationSidebar :active-id="chat.conversation?.id ?? null" @navigate="historyOpen = false" />
    </div>
    <button
      v-if="historyOpen"
      type="button"
      class="fixed inset-0 z-20 bg-black/30 lg:hidden"
      :aria-label="t('chat.closeHistory')"
      @click="historyOpen = false"
    />

    <section class="flex min-h-0 min-w-0 flex-col bg-bg">
      <header class="flex min-h-[86px] items-center gap-4 border-b border-border bg-surface px-5 py-3 lg:px-10">
        <button
          type="button"
          class="grid size-9 place-items-center rounded-lg border border-border text-muted lg:hidden"
          :aria-label="t('chat.openHistory')"
          :aria-expanded="historyOpen"
          @click="historyOpen = true"
        >
          <AppIcon name="chat" :size="17" />
        </button>
        <div class="min-w-0 flex-1">
          <h1 class="truncate text-[24px] leading-tight">{{ title || t('conversations.new') }}</h1>
          <p v-if="subtitle" class="mt-0.5 text-[13.5px] text-faint">{{ subtitle }}</p>
        </div>
        <span class="hidden h-9 items-center gap-2 rounded-full border border-border px-3.5 text-[13.5px] text-muted md:inline-flex">
          <AppIcon name="shield" :size="16" />{{ t('chat.scope') }}
        </span>
      </header>

      <div ref="scroller" class="min-h-0 flex-1 overflow-y-auto" @scroll.passive="onScroll">
        <div class="mx-auto flex max-w-[1030px] flex-col gap-8 px-5 py-10 lg:px-10">
          <AppSkeleton v-if="chat.loading" :lines="6" height="16px" />

          <ErrorState v-else-if="chat.loadError" :title="t('chat.loadErrorTitle')" :error="chat.loadError" @retry="chat.open(props.id ?? null)" />

          <EmptyState v-else-if="chat.messages.length === 0" icon="chat" :title="t('chat.emptyTitle')" :description="t('chat.emptyBody')" />

          <template v-else>
            <template v-for="message in chat.messages" :key="message.key">
              <div v-if="message.role === 'user'" class="flex justify-end">
                <p class="max-w-[78%] rounded-2xl rounded-br-md bg-primary px-5 py-3 text-[15px] whitespace-pre-line text-primary-ink">
                  <span class="sr-only">{{ t('chat.answer.question') }}: </span>{{ message.text }}
                </p>
              </div>
              <AnswerCard
                v-else
                :message="message"
                :busy="chat.streaming"
                :active-number="selectedView?.messageKey === message.key ? selectedView.number : null"
                @cite="openCitation(message.key, $event)"
                @retry="retry"
              />
            </template>
          </template>
        </div>
      </div>

      <div class="border-t border-border bg-surface px-5 pt-5 pb-3 lg:px-10">
        <ChatComposer
          ref="composer"
          v-model="chat.draft"
          :streaming="chat.streaming"
          :ready-documents="readyDocuments"
          :error="chat.composerError"
          @send="send"
          @stop="chat.stop()"
        />
      </div>
    </section>

    <div v-if="selectedView" class="citation-panel">
      <CitationPanel
        :citation="selectedView.citation"
        :number="selectedView.number"
        :related="selectedView.related"
        @close="selected = null"
      />
    </div>
  </div>
</template>

<style scoped>
/* Positioned and clipped so visually hidden labels inside the scrolling list never grow the page. */
.chat-layout {
  position: relative;
  overflow: hidden;
  display: grid;
  grid-template-columns: minmax(0, 1fr);
  height: 100%;
  min-height: 0;
}
.history {
  position: fixed;
  inset: 60px auto 0 0;
  z-index: 30;
  width: min(320px, 86vw);
  transform: translateX(-100%);
  transition: transform 0.2s;
}
.history.open {
  transform: none;
}
.citation-panel {
  position: fixed;
  inset: 60px 0 0 auto;
  z-index: 30;
  width: min(480px, 100vw);
  box-shadow: var(--shadow);
}
@media (min-width: 1024px) {
  .chat-layout {
    grid-template-columns: 300px minmax(0, 1fr);
  }
  .history {
    position: static;
    width: auto;
    min-height: 0;
    transform: none;
  }
}
@media (min-width: 1440px) {
  .chat-layout {
    grid-template-columns: 340px minmax(0, 1fr);
  }
  .chat-layout.with-panel {
    grid-template-columns: 340px minmax(0, 1fr) 480px;
  }
  .citation-panel {
    position: static;
    width: auto;
    min-height: 0;
    box-shadow: none;
  }
}
@media (prefers-reduced-motion: reduce) {
  .history {
    transition: none;
  }
}
</style>
