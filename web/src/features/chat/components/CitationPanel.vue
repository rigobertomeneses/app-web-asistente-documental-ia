<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'
import { documentsApi } from '@/api/endpoints'
import { isApiError } from '@/api/errors'
import type { Chunk, DocumentDetail } from '@/api/types'
import { AppButton, AppIcon, AppSkeleton, ErrorState } from '@/components'
import { citationClipboardText, highlightPassages, quoteRange, type ChatCitation } from '../citations'

const props = defineProps<{
  /** The citation that was opened. */
  citation: ChatCitation
  /** Its number in the answer. */
  number: number
  /** Every citation of the same source in that answer: all their passages are marked. */
  related: ChatCitation[]
}>()
const emit = defineEmits<{ close: [] }>()
const { t } = useI18n()

const chunk = ref<Chunk | null>(null)
const doc = ref<DocumentDetail | null>(null)
const loading = ref(false)
const error = ref<unknown>(null)
/** The chunk no longer exists (document deleted): the stored quote is all there is. */
const gone = ref(false)
const copyState = ref<'idle' | 'copied' | 'failed'>('idle')
let controller: AbortController | null = null
let copyTimer: ReturnType<typeof setTimeout> | undefined

async function load(): Promise<void> {
  controller?.abort()
  const own = new AbortController()
  controller = own
  chunk.value = null
  doc.value = null
  error.value = null
  gone.value = false
  copyState.value = 'idle'
  const { chunkId, documentId } = props.citation
  if (chunkId === null) {
    gone.value = true
    return
  }
  loading.value = true
  // The document gives the file name and the chunk count («fragmento n de m»); it is optional.
  const detail = documentsApi.get(documentId, own.signal).catch(() => null)
  try {
    const found = await documentsApi.chunk(chunkId, own.signal)
    if (own.signal.aborted) return
    chunk.value = found
    doc.value = await detail
  } catch (thrown) {
    if (own.signal.aborted) return
    if (isApiError(thrown) && thrown.status === 404) gone.value = true
    else error.value = thrown
  } finally {
    if (controller === own) loading.value = false
  }
}

watch(() => [props.citation.chunkId, props.citation.id, props.citation.quotedText], load, { immediate: true })
onBeforeUnmount(() => {
  controller?.abort()
  if (copyTimer) clearTimeout(copyTimer)
})

// Ranges are found on the raw chunk text. When shown, Markdown bold markers are hidden and a single line break (the
// source file's wrapping) reads as a space; blank lines still separate paragraphs.
const displayText = (text: string) => text.replaceAll('**', '').replace(/([^\n])\n(?=[^\n])/g, '$1 ')
const passages = computed(() =>
  chunk.value
    ? highlightPassages(chunk.value.text, props.related).map((run) => ({ ...run, text: displayText(run.text) }))
    : [],
)
const quoteFound = computed(() => !chunk.value || props.related.some((c) => quoteRange(chunk.value!.text, c) !== null))
const page = computed(() => chunk.value?.page ?? props.citation.page ?? null)
const metaLine = computed(() => {
  const parts: string[] = []
  if (doc.value?.fileName) parts.push(doc.value.fileName)
  if (page.value != null) parts.push(t('chat.panel.page', { page: page.value }))
  if (chunk.value) {
    const n = chunk.value.ordinal + 1
    parts.push(
      doc.value?.chunkCount
        ? t('chat.panel.fragment', { n, total: doc.value.chunkCount })
        : t('chat.panel.fragmentOnly', { n }),
    )
  }
  return parts.join(' · ')
})

async function copy(): Promise<void> {
  const label = page.value != null ? t('chat.answer.page', { page: page.value }) : null
  try {
    await navigator.clipboard.writeText(citationClipboardText(props.citation, label))
    copyState.value = 'copied'
  } catch {
    copyState.value = 'failed'
  }
  if (copyTimer) clearTimeout(copyTimer)
  copyTimer = setTimeout(() => (copyState.value = 'idle'), 2500)
}
</script>

<template>
  <aside class="flex h-full min-h-0 flex-col border-l border-border bg-surface" :aria-label="t('chat.panel.title')">
    <header class="flex items-center gap-3 border-b border-border px-6 py-4">
      <span class="grid h-6 min-w-6 place-items-center rounded-md bg-mark px-1.5 text-[12.5px] font-bold text-[#1b2240]">{{ number }}</span>
      <h2 class="flex-1 font-sans text-[16px] font-semibold">{{ t('chat.panel.title') }}</h2>
      <button
        type="button"
        class="grid size-9 place-items-center rounded-lg border border-border text-muted hover:bg-surface-2 hover:text-text"
        :aria-label="t('chat.panel.close')"
        @click="emit('close')"
      >
        <AppIcon name="close" :size="17" />
      </button>
    </header>

    <div class="border-b border-border px-6 py-5">
      <h3 class="text-[22px] leading-snug">{{ chunk?.documentTitle ?? citation.documentTitle }}</h3>
      <p v-if="metaLine" class="mt-1.5 text-[13px] text-faint">{{ metaLine }}</p>
    </div>

    <div class="min-h-0 flex-1 overflow-y-auto px-6 py-5">
      <AppSkeleton v-if="loading" :lines="6" height="14px" />

      <ErrorState v-else-if="error" :error="error" @retry="load" />

      <template v-else-if="gone">
        <p class="mb-4 rounded-md bg-surface-2 px-3 py-2 text-[13px] text-muted">{{ t('chat.panel.documentGone') }}</p>
        <blockquote class="passage font-serif">
          <mark>{{ citation.quotedText.replaceAll('**', '') }}</mark>
        </blockquote>
      </template>

      <template v-else-if="chunk">
        <p v-if="chunk.heading" class="mb-3 font-sans text-[13px] font-semibold tracking-wider text-muted uppercase">{{ chunk.heading }}</p>
        <div class="passage font-serif whitespace-pre-line">
          <template v-for="(run, i) in passages" :key="i"><mark v-if="run.marked">{{ run.text }}</mark><template v-else>{{ run.text }}</template></template>
        </div>
        <p v-if="!quoteFound" class="mt-4 text-[12.5px] text-faint">{{ t('chat.panel.notFound') }}</p>
      </template>
    </div>

    <footer class="flex flex-wrap gap-3 border-t border-border px-6 py-4">
      <RouterLink
        :to="{ name: 'document', params: { id: citation.documentId } }"
        class="inline-flex h-11 items-center gap-2 rounded-lg border border-border bg-surface px-4 text-[14.5px] font-medium text-text hover:bg-surface-2"
      >
        <AppIcon name="external" :size="17" />{{ t('chat.panel.openDocument') }}
      </RouterLink>
      <AppButton size="lg" :icon="copyState === 'copied' ? 'check' : 'copy'" @click="copy">
        {{ copyState === 'copied' ? t('chat.panel.copied') : copyState === 'failed' ? t('chat.panel.copyFailed') : t('chat.panel.copy') }}
      </AppButton>
      <span class="sr-only" aria-live="polite">{{ copyState === 'copied' ? t('chat.panel.copied') : '' }}</span>
    </footer>
  </aside>
</template>

<style scoped>
.passage {
  font-size: 17px;
  line-height: 1.75;
  color: var(--muted);
}
.passage mark {
  padding: 1px 2px;
  background: var(--mark-soft);
  border-bottom: 2px solid var(--mark);
  color: var(--text);
}
</style>
