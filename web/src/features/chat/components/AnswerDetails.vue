<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import type { Locale } from '@/api/types'
import { numberSources, type ChatCitation } from '../citations'
import { formatCost, formatInteger, formatScore, formatSeconds } from '../format'
import type { ChatMessage } from '../store'

// «Cómo se respondió»: what the search sent, what was cited and what it cost.
const props = defineProps<{ message: ChatMessage }>()
const emit = defineEmits<{ cite: [index: number] }>()
const { t, locale } = useI18n()
const lang = computed(() => locale.value as Locale)

const numbered = computed(() => numberSources(props.message.citations))
const citedChunks = computed(
  () => new Set(props.message.citations.map((c: ChatCitation) => c.chunkId).filter((id) => id !== null)),
)
const pageLabel = (page?: number | null) => (page != null ? t('chat.answer.page', { page }) : '')

const usageRows = computed(() => {
  const usage = props.message.usage
  if (!usage) return []
  const provider = usage.provider === 'fake' ? t('chat.details.providerFake') : t('chat.details.providerClaude')
  return [
    { label: t('chat.details.model'), value: `${usage.model} · ${provider}` },
    { label: t('chat.details.input'), value: formatInteger(usage.inputTokens, lang.value) },
    { label: t('chat.details.output'), value: formatInteger(usage.outputTokens, lang.value) },
    { label: t('chat.details.cacheRead'), value: formatInteger(usage.cacheReadTokens, lang.value) },
    { label: t('chat.details.cacheWrite'), value: formatInteger(usage.cacheWriteTokens, lang.value) },
    { label: t('chat.details.latency'), value: formatSeconds(usage.latencyMs, lang.value) },
    { label: t('chat.details.cost'), value: formatCost(usage.costUsd, lang.value) },
  ]
})
</script>

<template>
  <div class="mt-3 grid gap-4 rounded-lg border border-border bg-surface-2 p-4 text-[13px] md:grid-cols-[1fr_auto]">
    <div class="min-w-0">
      <template v-if="message.sources">
        <h4 class="mb-2 font-sans text-[12px] font-semibold tracking-wide text-faint uppercase">{{ t('chat.details.sent') }}</h4>
        <ol class="flex flex-col gap-1.5">
          <li v-for="(source, i) in message.sources" :key="source.chunkId" class="flex items-baseline gap-2">
            <span class="w-5 shrink-0 text-right text-faint tabular-nums">{{ i + 1 }}.</span>
            <span class="min-w-0 flex-1 truncate text-text">
              {{ source.documentTitle }}<template v-if="source.page != null"> · {{ pageLabel(source.page) }}</template>
            </span>
            <span class="shrink-0 text-muted tabular-nums">{{ t('chat.details.score', { score: formatScore(source.score, lang) }) }}</span>
            <span
              v-if="citedChunks.has(source.chunkId)"
              class="shrink-0 rounded-full bg-mark-soft px-2 text-[11.5px] font-semibold text-text"
            >{{ t('chat.details.cited') }}</span>
            <span
              v-if="source.suspectedInstruction"
              class="shrink-0 rounded-full border border-border px-2 text-[11.5px] font-semibold text-muted"
              :title="t('chat.details.ignoredHint')"
            >{{ t('chat.details.ignored') }}</span>
          </li>
        </ol>
      </template>
      <template v-else>
        <h4 class="mb-2 font-sans text-[12px] font-semibold tracking-wide text-faint uppercase">{{ t('chat.details.citedList') }}</h4>
        <ol v-if="numbered.length" class="mb-2 flex flex-col gap-1.5">
          <li v-for="source in numbered" :key="source.key">
            <button type="button" class="text-left text-text hover:text-primary" @click="emit('cite', source.indexes[0])">
              <b>{{ source.number }}.</b> {{ source.citation.documentTitle }}<template v-if="source.citation.page != null"> · {{ pageLabel(source.citation.page) }}</template>
            </button>
          </li>
        </ol>
        <p class="text-muted">{{ t('chat.details.scoresOnlyLive') }}</p>
      </template>
    </div>
    <div class="md:min-w-56">
      <h4 class="mb-2 font-sans text-[12px] font-semibold tracking-wide text-faint uppercase">{{ t('chat.details.usage') }}</h4>
      <dl v-if="usageRows.length" class="grid grid-cols-[auto_auto] gap-x-4 gap-y-1">
        <template v-for="row in usageRows" :key="row.label">
          <dt class="text-muted">{{ row.label }}</dt>
          <dd class="text-right text-text tabular-nums">{{ row.value }}</dd>
        </template>
      </dl>
      <p v-else class="text-muted">{{ t('chat.details.noUsage') }}</p>
    </div>
  </div>
</template>
