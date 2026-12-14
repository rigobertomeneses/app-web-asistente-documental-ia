<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, useRouter } from 'vue-router'
import { documentsApi } from '@/api/endpoints'
import type { Chunk, DocumentDetail, Locale } from '@/api/types'
import { AppButton, AppCard, AppIcon, AppSkeleton, EmptyState, ErrorState, StatusBadge } from '@/components'
import { useAuthStore } from '@/features/auth/store'
import { errorMessage } from '@/i18n/errors'
import ConfirmDialog from './components/ConfirmDialog.vue'
import { formatBytes, formatDate, formatInteger, matchesText, typeLabel } from './files'
import './i18n'

const props = defineProps<{ id: number }>()

const POLL_MS = 2000
const CHUNK_PAGE_SIZE = 100
const MAX_CHUNK_PAGES = 20 // 2 000 fragments: far above a 10 MB document split by heading and page
const CLAMP_CHARS = 280

const { t, locale } = useI18n()
const lang = computed(() => locale.value as Locale)
const router = useRouter()
const auth = useAuthStore()
const canManage = computed(() => auth.can('documents.manage'))

const doc = ref<DocumentDetail | null>(null)
const loading = ref(true)
const loadError = ref<unknown>(null)
const chunks = ref<Chunk[]>([])
const chunksLoading = ref(false)
const chunksError = ref<unknown>(null)
const query = ref('')
const expanded = ref(new Set<number>())
let pollTimer: ReturnType<typeof setTimeout> | undefined
let controller: AbortController | null = null

async function loadChunks(id: number, signal: AbortSignal): Promise<void> {
  chunksLoading.value = true
  chunksError.value = null
  try {
    const all: Chunk[] = []
    for (let page = 1; page <= MAX_CHUNK_PAGES; page++) {
      const result = await documentsApi.chunks(id, { page, pageSize: CHUNK_PAGE_SIZE }, signal)
      all.push(...result.items)
      if (all.length >= result.total || result.items.length === 0) break
    }
    if (!signal.aborted) chunks.value = all
  } catch (error) {
    if (!signal.aborted) chunksError.value = error
  } finally {
    if (!signal.aborted) chunksLoading.value = false
  }
}

async function load(silent = false): Promise<void> {
  if (pollTimer) clearTimeout(pollTimer)
  controller?.abort()
  const current = new AbortController()
  controller = current
  const id = props.id
  if (!silent) {
    loading.value = true
    loadError.value = null
    chunks.value = []
  }
  try {
    const detail = await documentsApi.get(id, current.signal)
    if (current.signal.aborted) return
    doc.value = detail
    if (detail.status === 'processing') {
      pollTimer = setTimeout(() => load(true), POLL_MS)
    } else if (detail.status === 'ready') {
      await loadChunks(id, current.signal)
    }
  } catch (error) {
    if (current.signal.aborted) return
    if (!silent || !doc.value) loadError.value = error
  } finally {
    if (!current.signal.aborted) loading.value = false
  }
}

watch(
  () => props.id,
  () => {
    doc.value = null
    query.value = ''
    expanded.value = new Set()
    load()
  },
  { immediate: true },
)

onBeforeUnmount(() => {
  if (pollTimer) clearTimeout(pollTimer)
  controller?.abort()
})

// ---- Fragments: filter in the browser, long ones clamped ----

const visibleChunks = computed(() => chunks.value.filter((c) => matchesText([c.heading, c.text], query.value)))

function toggle(id: number): void {
  const next = new Set(expanded.value)
  if (next.has(id)) next.delete(id)
  else next.add(id)
  expanded.value = next
}

function shown(chunk: Chunk): string {
  if (expanded.value.has(chunk.id) || chunk.text.length <= CLAMP_CHARS) return chunk.text
  return `${chunk.text.slice(0, CLAMP_CHARS).trimEnd()}…`
}

const ordinalWidth = computed(() => Math.max(2, String(chunks.value.length).length))
/** 1-based like the citation panel («fragmento 3 de 9»); the API ordinal starts at 0. */
function ordinal(chunk: Chunk): string {
  return `#${String(chunk.ordinal + 1).padStart(ordinalWidth.value, '0')}`
}

const badge = computed(() => {
  const status = doc.value?.status
  if (status === 'ready') return t('documents.detail.readyBadge')
  if (status === 'processing') return t('documents.detail.processingBadge')
  return t('documents.detail.failedBadge')
})

// ---- Delete ----

const confirming = ref(false)
const deleting = ref(false)
const deleteError = ref<string | null>(null)

async function confirmDelete(): Promise<void> {
  if (!doc.value) return
  deleting.value = true
  deleteError.value = null
  try {
    await documentsApi.remove(doc.value.id)
    confirming.value = false
    await router.push({ name: 'documents' })
  } catch (error) {
    deleteError.value = errorMessage(error)
  } finally {
    deleting.value = false
  }
}
</script>

<template>
  <div class="min-h-full bg-bg" data-testid="DocumentDetailPage">
    <header class="flex flex-wrap items-center gap-4 border-b border-border bg-surface px-5 py-4 lg:px-10">
      <div class="min-w-0 flex-1">
        <nav class="text-[13.5px] text-faint" :aria-label="t('documents.detail.breadcrumb')">
          <RouterLink :to="{ name: 'documents' }" class="hover:text-primary hover:underline">{{ t('documents.detail.breadcrumb') }}</RouterLink>
          <span aria-hidden="true"> /</span>
        </nav>
        <h1 class="truncate text-[26px] leading-tight">{{ doc?.title ?? '…' }}</h1>
      </div>
      <AppButton v-if="canManage && doc" variant="danger" size="lg" icon="trash" @click="confirming = true">
        {{ t('documents.detail.delete') }}
      </AppButton>
    </header>

    <div class="mx-auto max-w-[1400px] px-5 py-6 lg:px-10">
      <AppCard v-if="loading && !doc"><AppSkeleton :lines="6" height="16px" /></AppCard>

      <AppCard v-else-if="loadError || !doc" :padded="false">
        <ErrorState :title="t('documents.detail.loadError')" :error="loadError" @retry="load()" />
      </AppCard>

      <div v-else class="grid gap-6 lg:grid-cols-[380px_minmax(0,1fr)]">
        <aside class="flex flex-col gap-5">
          <AppCard>
            <StatusBadge :status="doc.status">{{ badge }}</StatusBadge>
            <p v-if="doc.status === 'failed'" class="mt-3 text-[13.5px] text-bad">{{ doc.failureReason || t('documents.failedFallback') }}</p>
            <dl class="mt-4 grid grid-cols-[110px_minmax(0,1fr)] gap-x-3 gap-y-3 text-[14.5px]">
              <dt class="text-muted">{{ t('documents.detail.file') }}</dt>
              <dd class="break-words">{{ doc.fileName }}</dd>
              <dt class="text-muted">{{ t('documents.detail.type') }}</dt>
              <dd>{{ typeLabel(doc.fileName, doc.mediaType) }}</dd>
              <dt class="text-muted">{{ t('documents.detail.size') }}</dt>
              <dd class="tabular-nums">{{ formatBytes(doc.sizeBytes, lang) }}</dd>
              <dt class="text-muted">{{ t('documents.detail.pages') }}</dt>
              <dd class="tabular-nums">{{ doc.status === 'ready' && doc.pageCount ? formatInteger(doc.pageCount, lang) : '—' }}</dd>
              <dt class="text-muted">{{ t('documents.detail.chunks') }}</dt>
              <dd class="tabular-nums">{{ doc.status === 'ready' ? formatInteger(doc.chunkCount, lang) : '—' }}</dd>
              <dt class="text-muted">{{ t('documents.detail.uploaded') }}</dt>
              <dd>{{ t('documents.detail.uploadedValue', { name: doc.uploadedBy, date: formatDate(doc.uploadedAt, lang) }) }}</dd>
            </dl>
          </AppCard>
          <p class="rounded-card border-l-4 border-warn bg-warn-soft px-5 py-4 text-[14px] text-text">
            {{ t('documents.detail.editNote') }}
          </p>
        </aside>

        <section class="min-w-0" :aria-labelledby="`fragments-${doc.id}`">
          <div class="mb-4 flex flex-wrap items-center gap-3">
            <h2 :id="`fragments-${doc.id}`" class="font-sans text-[16px] font-semibold">
              {{ t('documents.detail.fragments') }}
              <span class="ml-1.5 font-normal text-faint">{{ t('documents.detail.fragmentsHint', { n: formatInteger(doc.chunkCount, lang) }) }}</span>
            </h2>
            <label v-if="doc.status === 'ready'" class="relative ml-auto block w-full sm:w-[330px]">
              <span class="sr-only">{{ t('documents.detail.searchLabel') }}</span>
              <AppIcon name="search" :size="17" class="pointer-events-none absolute top-1/2 left-3.5 -translate-y-1/2 text-faint" />
              <input
                v-model="query"
                type="search"
                :placeholder="t('documents.detail.searchPlaceholder')"
                class="h-11 w-full rounded-lg border border-border bg-surface pr-3 pl-10 text-[14px] placeholder:text-faint"
              />
            </label>
          </div>

          <AppCard v-if="doc.status === 'processing'" :padded="false">
            <EmptyState icon="refresh" :title="t('documents.detail.processingTitle')" :description="t('documents.detail.processingBody')" />
          </AppCard>
          <AppCard v-else-if="doc.status === 'failed'" :padded="false">
            <EmptyState icon="warning" :title="t('documents.detail.failedTitle')" :description="doc.failureReason || t('documents.failedFallback')" />
          </AppCard>
          <AppCard v-else-if="chunksLoading && chunks.length === 0"><AppSkeleton :lines="8" height="14px" /></AppCard>
          <AppCard v-else-if="chunksError" :padded="false">
            <ErrorState :title="t('documents.detail.chunksError')" :error="chunksError" @retry="load()" />
          </AppCard>
          <AppCard v-else-if="chunks.length === 0" :padded="false">
            <EmptyState icon="document" :title="t('documents.detail.noChunks')" />
          </AppCard>
          <AppCard v-else-if="visibleChunks.length === 0" :padded="false">
            <EmptyState icon="search" :title="t('documents.detail.noMatch', { q: query.trim() })" />
          </AppCard>

          <ol v-else class="flex flex-col gap-3.5">
            <li v-for="chunk in visibleChunks" :key="chunk.id">
              <article class="rounded-card border border-border bg-surface px-6 py-4 shadow-card">
                <header class="flex flex-wrap items-baseline gap-x-3 gap-y-1">
                  <span class="text-[13.5px] text-faint tabular-nums">{{ ordinal(chunk) }}</span>
                  <h3 class="min-w-0 flex-1 font-sans text-[16px] font-semibold">{{ chunk.heading || t('documents.detail.untitled') }}</h3>
                  <span class="text-[13.5px] text-faint">
                    {{ chunk.page != null ? t('documents.detail.page', { page: chunk.page }) : t('documents.detail.noPage') }}
                  </span>
                </header>
                <p class="mt-2 font-serif text-[16px] leading-relaxed whitespace-pre-line text-muted">{{ shown(chunk) }}</p>
                <button
                  v-if="chunk.text.length > CLAMP_CHARS"
                  type="button"
                  class="mt-1 text-[13.5px] font-medium text-primary hover:underline"
                  :aria-expanded="expanded.has(chunk.id)"
                  @click="toggle(chunk.id)"
                >
                  {{ expanded.has(chunk.id) ? t('documents.detail.showLess') : t('documents.detail.showMore') }}
                </button>
              </article>
            </li>
          </ol>
        </section>
      </div>
    </div>

    <ConfirmDialog
      :open="confirming"
      :title="t('documents.confirm.title', { title: doc?.title ?? '' })"
      :body="t('documents.confirm.body')"
      :confirm-label="t('documents.confirm.confirm')"
      :cancel-label="t('documents.confirm.cancel')"
      :busy="deleting"
      :error="deleteError"
      @confirm="confirmDelete"
      @cancel="confirming = false"
    />
  </div>
</template>
