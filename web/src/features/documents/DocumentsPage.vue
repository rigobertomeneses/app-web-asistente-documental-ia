<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { documentsApi } from '@/api/endpoints'
import type { DocumentStatus, DocumentSummary, Locale } from '@/api/types'
import { AppButton, AppCard, AppChip, AppIcon, AppSkeleton, EmptyState, ErrorState, StatusBadge } from '@/components'
import { useAuthStore } from '@/features/auth/store'
import { errorMessage } from '@/i18n/errors'
import ConfirmDialog from './components/ConfirmDialog.vue'
import FileTypeTile from './components/FileTypeTile.vue'
import UploadDropzone from './components/UploadDropzone.vue'
import { checkFile, formatDate, formatInteger, hasProcessing, indexedChunks } from './files'
import './i18n'

const PAGE_SIZE = 50
const POLL_MS = 2000
const SEARCH_DELAY_MS = 300
const STATUSES: readonly DocumentStatus[] = ['ready', 'processing', 'failed']

const { t, locale } = useI18n()
const lang = computed(() => locale.value as Locale)
const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const canManage = computed(() => auth.can('documents.manage'))

// ---- Filters (kept in the address, so the global search can open this page with ?q=) ----

function queryText(value: unknown): string {
  return typeof value === 'string' ? value : ''
}
function queryStatus(value: unknown): DocumentStatus | null {
  return typeof value === 'string' && (STATUSES as readonly string[]).includes(value) ? (value as DocumentStatus) : null
}

const search = ref(queryText(route.query.q))
const status = ref<DocumentStatus | null>(queryStatus(route.query.status))
const page = ref(1)

watch(
  () => [route.query.q, route.query.status],
  ([q, s]) => {
    if (queryText(q) !== search.value) search.value = queryText(q)
    status.value = queryStatus(s)
  },
)

let searchTimer: ReturnType<typeof setTimeout> | undefined
watch(search, (value) => {
  if (searchTimer) clearTimeout(searchTimer)
  searchTimer = setTimeout(() => {
    page.value = 1
    router.replace({ query: { ...route.query, q: value.trim() || undefined } })
  }, SEARCH_DELAY_MS)
})

function setStatus(value: DocumentStatus | null): void {
  page.value = 1
  router.replace({ query: { ...route.query, status: value ?? undefined } })
}

function clearFilters(): void {
  search.value = ''
  page.value = 1
  router.replace({ query: {} })
}

const filtered = computed(() => Boolean(queryText(route.query.q).trim()) || status.value !== null)

// ---- List, refreshed every 2 s while something is processing ----

const items = ref<DocumentSummary[]>([])
const total = ref(0)
const loading = ref(true)
const loadError = ref<unknown>(null)
const failureReasons = ref<Record<number, string>>({})
let pollTimer: ReturnType<typeof setTimeout> | undefined
let controller: AbortController | null = null
let disposed = false

const pages = computed(() => Math.max(1, Math.ceil(total.value / PAGE_SIZE)))

async function load(silent = false): Promise<void> {
  if (pollTimer) clearTimeout(pollTimer)
  controller?.abort()
  const current = new AbortController()
  controller = current
  if (!silent) {
    loading.value = true
    loadError.value = null
  }
  try {
    const result = await documentsApi.list(
      { q: queryText(route.query.q).trim() || undefined, status: queryStatus(route.query.status) ?? undefined, page: page.value, pageSize: PAGE_SIZE },
      current.signal,
    )
    if (current.signal.aborted) return
    items.value = result.items
    total.value = result.total
    loadError.value = null
    loadFailureReasons(result.items)
  } catch (error) {
    if (current.signal.aborted) return
    // A failed background refresh keeps the rows on screen; only a first load shows the error.
    if (!silent || items.value.length === 0) loadError.value = error
  } finally {
    if (!current.signal.aborted) {
      loading.value = false
      if (!disposed && hasProcessing(items.value)) pollTimer = setTimeout(() => load(true), POLL_MS)
    }
  }
}

/** The summary has no failure reason: ask the detail once per failed document. */
function loadFailureReasons(list: readonly DocumentSummary[]): void {
  for (const doc of list) {
    if (doc.status !== 'failed' || doc.id in failureReasons.value) continue
    failureReasons.value = { ...failureReasons.value, [doc.id]: '' }
    documentsApi
      .get(doc.id)
      .then((detail) => {
        failureReasons.value = { ...failureReasons.value, [doc.id]: detail.failureReason ?? '' }
      })
      .catch(() => undefined)
  }
}

watch(
  () => [route.query.q, route.query.status, page.value],
  () => load(),
)

onMounted(() => load())
onBeforeUnmount(() => {
  disposed = true
  if (pollTimer) clearTimeout(pollTimer)
  if (searchTimer) clearTimeout(searchTimer)
  controller?.abort()
})

const subtitle = computed(() => {
  const count = t('documents.summary', total.value)
  if (total.value === 0) return count
  return `${count} · ${t('documents.chunks', { n: formatInteger(indexedChunks(items.value), lang.value) })}`
})

// ---- Upload ----

interface UploadEntry {
  key: number
  name: string
  state: 'uploading' | 'error'
  message?: string
}

const uploads = ref<UploadEntry[]>([])
const dropzone = ref<{ open: () => void } | null>(null)
let uploadKey = 0

function updateUpload(key: number, patch: Partial<UploadEntry> | null): void {
  uploads.value = patch === null
    ? uploads.value.filter((u) => u.key !== key)
    : uploads.value.map((u) => (u.key === key ? { ...u, ...patch } : u))
}

async function uploadFiles(files: File[]): Promise<void> {
  for (const file of files) {
    const key = ++uploadKey
    const problem = checkFile(file)
    if (problem) {
      uploads.value = [...uploads.value, { key, name: file.name, state: 'error', message: t(`documents.problems.${problem}`) }]
      continue
    }
    uploads.value = [...uploads.value, { key, name: file.name, state: 'uploading' }]
    try {
      await documentsApi.upload(file)
      updateUpload(key, null)
      if (page.value !== 1) page.value = 1
      else await load(true)
    } catch (error) {
      updateUpload(key, { state: 'error', message: errorMessage(error) })
    }
  }
}

// ---- Delete ----

const toDelete = ref<DocumentSummary | null>(null)
const deleting = ref(false)
const deleteError = ref<string | null>(null)
const notice = ref('')

function askDelete(doc: DocumentSummary): void {
  deleteError.value = null
  toDelete.value = doc
}

async function confirmDelete(): Promise<void> {
  const doc = toDelete.value
  if (!doc) return
  deleting.value = true
  deleteError.value = null
  try {
    await documentsApi.remove(doc.id)
    toDelete.value = null
    notice.value = t('documents.deleted', { title: doc.title })
    if (items.value.length === 1 && page.value > 1) page.value -= 1
    else await load(true)
  } catch (error) {
    deleteError.value = errorMessage(error)
  } finally {
    deleting.value = false
  }
}

function failureText(doc: DocumentSummary): string {
  return failureReasons.value[doc.id] || t('documents.failedFallback')
}
</script>

<template>
  <div class="min-h-full bg-bg" data-testid="DocumentsPage">
    <header class="flex flex-wrap items-center gap-4 border-b border-border bg-surface px-5 py-4 lg:px-10">
      <div class="min-w-0 flex-1">
        <h1 class="text-[26px] leading-tight">{{ t('documents.title') }}</h1>
        <p class="mt-0.5 text-[13.5px] text-faint">{{ subtitle }}</p>
      </div>
      <label class="relative block w-full sm:w-[340px]">
        <span class="sr-only">{{ t('documents.searchLabel') }}</span>
        <AppIcon name="search" :size="17" class="pointer-events-none absolute top-1/2 left-3.5 -translate-y-1/2 text-faint" />
        <input
          v-model="search"
          type="search"
          :placeholder="t('documents.searchPlaceholder')"
          class="h-11 w-full rounded-lg border border-border bg-surface-2 pr-3 pl-10 text-[14px] placeholder:text-faint"
        />
      </label>
      <AppButton v-if="canManage" variant="primary" size="lg" icon="arrowUp" @click="dropzone?.open()">
        {{ t('documents.upload') }}
      </AppButton>
    </header>

    <div class="mx-auto flex max-w-[1400px] flex-col gap-5 px-5 py-6 lg:px-10">
      <UploadDropzone v-if="canManage" ref="dropzone" @files="uploadFiles" />
      <p v-else class="flex items-center gap-2 rounded-card border border-border bg-surface px-4 py-3 text-[13.5px] text-muted">
        <AppIcon name="lock" :size="16" />{{ t('documents.staffNote') }}
      </p>

      <ul v-if="uploads.length > 0" class="flex flex-col gap-2" :aria-label="t('documents.uploads.label')" aria-live="polite">
        <li
          v-for="entry in uploads"
          :key="entry.key"
          class="flex items-center gap-3 rounded-lg border px-4 py-2.5 text-[13.5px]"
          :class="entry.state === 'error' ? 'border-bad/40 bg-bad-soft text-bad' : 'border-border bg-surface text-muted'"
        >
          <AppIcon :name="entry.state === 'error' ? 'warning' : 'refresh'" :size="16" :class="entry.state === 'uploading' ? 'animate-spin' : ''" />
          <span class="font-medium text-text">{{ entry.name }}</span>
          <span class="min-w-0 flex-1">{{ entry.state === 'error' ? entry.message : t('documents.uploads.uploading') }}</span>
          <button
            v-if="entry.state === 'error'"
            type="button"
            class="grid size-7 place-items-center rounded-md hover:bg-surface"
            :aria-label="t('documents.uploads.dismiss')"
            @click="updateUpload(entry.key, null)"
          >
            <AppIcon name="close" :size="15" />
          </button>
        </li>
      </ul>

      <p v-if="notice" class="sr-only" role="status">{{ notice }}</p>

      <div class="flex flex-wrap items-center gap-2" role="group" :aria-label="t('documents.filters.label')">
        <AppChip as="button" :active="status === null" @click="setStatus(null)">{{ t('documents.filters.all') }}</AppChip>
        <AppChip v-for="s in STATUSES" :key="s" as="button" :active="status === s" @click="setStatus(s)">
          {{ t(`documents.filters.${s}`) }}
        </AppChip>
      </div>

      <AppCard :padded="false" class="overflow-hidden">
        <div v-if="loading && items.length === 0" class="p-6"><AppSkeleton :lines="6" height="18px" /></div>

        <ErrorState v-else-if="loadError" :title="t('documents.loadError')" :error="loadError" @retry="load()" />

        <EmptyState
          v-else-if="items.length === 0 && filtered"
          icon="search"
          :title="t('documents.noMatchTitle')"
          :description="t('documents.noMatchBody')"
        >
          <AppButton @click="clearFilters">{{ t('documents.clearFilters') }}</AppButton>
        </EmptyState>

        <EmptyState
          v-else-if="items.length === 0"
          icon="document"
          :title="t('documents.emptyTitle')"
          :description="canManage ? t('documents.emptyOwner') : t('documents.emptyStaff')"
        />

        <div v-else class="overflow-x-auto">
          <table class="w-full min-w-[760px] text-left">
            <thead class="bg-surface-2 text-[12.5px] font-semibold tracking-wider text-muted uppercase">
              <tr>
                <th scope="col" class="px-6 py-3.5">{{ t('documents.columns.document') }}</th>
                <th scope="col" class="px-4 py-3.5">{{ t('documents.columns.status') }}</th>
                <th scope="col" class="px-4 py-3.5 text-right">{{ t('documents.columns.pages') }}</th>
                <th scope="col" class="px-4 py-3.5 text-right">{{ t('documents.columns.chunks') }}</th>
                <th scope="col" class="hidden px-4 py-3.5 md:table-cell">{{ t('documents.columns.uploadedBy') }}</th>
                <th scope="col" class="hidden px-4 py-3.5 md:table-cell">{{ t('documents.columns.date') }}</th>
                <th v-if="canManage" scope="col" class="px-4 py-3.5"><span class="sr-only">{{ t('documents.columns.actions') }}</span></th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="doc in items" :key="doc.id" class="border-t border-border align-middle hover:bg-surface-2/60">
                <td class="px-6 py-3.5">
                  <div class="flex items-center gap-4">
                    <FileTypeTile :file-name="doc.fileName" :media-type="doc.mediaType" :failed="doc.status === 'failed'" />
                    <div class="min-w-0">
                      <RouterLink
                        :to="{ name: 'document', params: { id: doc.id } }"
                        class="block text-[15px] font-semibold text-text hover:text-primary hover:underline"
                      >
                        {{ doc.title }}
                      </RouterLink>
                      <p class="truncate text-[13.5px] text-muted">{{ doc.fileName }}</p>
                      <div
                        v-if="doc.status === 'processing'"
                        class="processing-bar mt-1.5 h-1.5 w-40 overflow-hidden rounded-full bg-border"
                        :title="t('documents.processingHint')"
                      >
                        <span class="block h-full w-1/2 rounded-full bg-warn" />
                      </div>
                      <p v-if="doc.status === 'failed'" class="mt-0.5 text-[13.5px] text-bad">{{ failureText(doc) }}</p>
                    </div>
                  </div>
                </td>
                <td class="px-4 py-3.5"><StatusBadge :status="doc.status" /></td>
                <td class="px-4 py-3.5 text-right text-[15px] tabular-nums">{{ doc.status === 'ready' && doc.pageCount ? formatInteger(doc.pageCount, lang) : '—' }}</td>
                <td class="px-4 py-3.5 text-right text-[15px] tabular-nums">{{ doc.status === 'ready' ? formatInteger(doc.chunkCount, lang) : '—' }}</td>
                <td class="hidden px-4 py-3.5 text-[14.5px] text-muted md:table-cell">{{ doc.uploadedBy }}</td>
                <td class="hidden px-4 py-3.5 text-[14.5px] text-muted tabular-nums md:table-cell">{{ formatDate(doc.uploadedAt, lang) }}</td>
                <td v-if="canManage" class="px-4 py-3.5 text-right">
                  <button
                    type="button"
                    class="grid size-9 place-items-center rounded-lg text-faint hover:bg-bad-soft hover:text-bad"
                    :aria-label="t('documents.deleteLabel', { title: doc.title })"
                    @click="askDelete(doc)"
                  >
                    <AppIcon name="trash" :size="18" />
                  </button>
                </td>
              </tr>
            </tbody>
          </table>
        </div>
      </AppCard>

      <nav v-if="pages > 1" class="flex items-center justify-end gap-3 text-[13.5px] text-muted" :aria-label="t('documents.pager.label')">
        <span>{{ t('documents.pager.position', { page, pages }) }}</span>
        <AppButton size="sm" :disabled="page <= 1" @click="page -= 1">{{ t('documents.pager.previous') }}</AppButton>
        <AppButton size="sm" :disabled="page >= pages" @click="page += 1">{{ t('documents.pager.next') }}</AppButton>
      </nav>
    </div>

    <ConfirmDialog
      :open="toDelete !== null"
      :title="t('documents.confirm.title', { title: toDelete?.title ?? '' })"
      :body="t('documents.confirm.body')"
      :confirm-label="t('documents.confirm.confirm')"
      :cancel-label="t('documents.confirm.cancel')"
      :busy="deleting"
      :error="deleteError"
      @confirm="confirmDelete"
      @cancel="toDelete = null"
    />
  </div>
</template>

<style scoped>
/* No progress comes from the API while indexing: the bar only says «working». */
.processing-bar span {
  animation: processing 1.4s ease-in-out infinite;
}
@keyframes processing {
  0% {
    transform: translateX(-100%);
  }
  100% {
    transform: translateX(200%);
  }
}
@media (prefers-reduced-motion: reduce) {
  .processing-bar span {
    animation: none;
  }
}
</style>
