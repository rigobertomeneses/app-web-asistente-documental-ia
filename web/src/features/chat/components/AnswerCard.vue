<script setup lang="ts">
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import type { Locale } from '@/api/types'
import { AppButton, AppIcon, AppSpinner } from '@/components'
import { errorMessage } from '@/i18n/errors'
import { numberSources } from '../citations'
import { formatCost, formatInteger, formatSeconds, totalTokens } from '../format'
import type { ChatMessage } from '../store'
import AnswerDetails from './AnswerDetails.vue'
import AnswerText from './AnswerText.vue'

const props = defineProps<{
  message: ChatMessage
  /** Number of this answer's source open in the side panel, if any. */
  activeNumber?: number | null
  /** Another question is being answered: «Volver a preguntar» waits. */
  busy?: boolean
}>()
const emit = defineEmits<{ cite: [index: number]; retry: [question: string] }>()

const { t, locale } = useI18n()
const lang = computed(() => locale.value as Locale)
const open = ref(false)

const sources = computed(() => numberSources(props.message.citations))
const isNoSources = computed(
  () =>
    props.message.stopReason === 'no_sources' ||
    (props.message.streaming && props.message.sources !== null && props.message.sources.length === 0),
)
const isRefused = computed(() => props.message.stopReason === 'refused')
const isCancelled = computed(() => props.message.stopReason === 'cancelled')
const isSearching = computed(() => props.message.streaming && props.message.text === '' && props.message.sources === null)
const showText = computed(() => !isNoSources.value && !isRefused.value && (props.message.text !== '' || props.message.streaming))
const showMeta = computed(() => !props.message.streaming && (props.message.usage !== null || isNoSources.value))
const pageLabel = (page?: number | null) => (page != null ? t('chat.answer.page', { page }) : '')
</script>

<template>
  <article class="flex gap-3.5" :aria-label="t('chat.answer.label')" :aria-busy="message.streaming || undefined">
    <span class="mt-1 grid size-9 shrink-0 place-items-center rounded-lg bg-primary-soft text-primary" aria-hidden="true">
      <AppIcon name="sparkle" :size="17" />
    </span>

    <div class="min-w-0 flex-1 rounded-card border border-border bg-surface px-6 py-5 shadow-card">
      <!-- Search still running -->
      <p v-if="isSearching" class="flex items-center gap-2 text-[14px] text-primary" role="status">
        <AppSpinner :size="16" /> {{ t('chat.answer.searching') }}
      </p>

      <!-- «No sé»: nothing above the threshold, model not called -->
      <template v-else-if="isNoSources">
        <p class="mb-3 text-[15px] font-semibold text-text">{{ message.text || t('chat.answer.noSeTitle') }}</p>
        <div class="rounded-md border-l-4 border-warn bg-warn-soft px-4 py-3 text-[14px] leading-relaxed text-text">
          <b>{{ t('chat.answer.searchedLabel') }}</b> {{ t('chat.answer.searchedBody', { question: message.question }) }}
        </div>
      </template>

      <!-- Refusal: no text, no citations -->
      <div v-else-if="isRefused" class="rounded-md border-l-4 border-bad bg-bad-soft px-4 py-3 text-[14px]" role="note">
        <p class="flex items-center gap-2 font-semibold text-bad"><AppIcon name="shield" :size="17" />{{ t('chat.answer.refusedTitle') }}</p>
        <p class="mt-1 text-text">{{ t('chat.answer.refusedBody') }}</p>
      </div>

      <AnswerText
        v-if="showText"
        :text="message.text"
        :citations="isRefused ? [] : message.citations"
        :active-number="activeNumber"
        :streaming="message.streaming"
        @cite="emit('cite', $event)"
      />
      <p v-if="!showText && !isSearching && !isNoSources && !isRefused && !message.error" class="text-muted">{{ t('chat.answer.empty') }}</p>

      <p v-if="message.streaming && !isSearching && !isNoSources" class="mt-3 flex items-center gap-2 text-[13.5px] font-medium text-primary" role="status">
        <AppIcon name="sparkle" :size="15" />
        {{ t('chat.answer.writing', message.sources?.length ?? 0) }}
      </p>

      <p v-if="isCancelled" class="mt-3 flex items-center gap-2 text-[13px] text-warn">
        <AppIcon name="stop" :size="15" />{{ t('chat.answer.cancelled') }}
      </p>

      <div v-if="message.error" role="alert" class="mt-3 rounded-md border-l-4 border-bad bg-bad-soft px-4 py-3 text-[14px]">
        <p class="font-semibold text-bad">{{ t('chat.answer.failedTitle') }}</p>
        <p class="mt-0.5 text-text">{{ errorMessage(message.error) }} {{ t('chat.answer.failedHint') }}</p>
        <AppButton size="sm" icon="refresh" class="mt-2" :disabled="busy" @click="emit('retry', message.question)">
          {{ t('chat.answer.retry') }}
        </AppButton>
      </div>

      <!-- Sources at the foot -->
      <div v-if="sources.length && !isRefused" class="mt-4 border-t border-dashed border-border pt-4">
        <h4 class="sr-only">{{ t('chat.answer.sources') }}</h4>
        <ul class="flex flex-wrap gap-2.5">
          <li v-for="source in sources" :key="source.key">
            <button
              type="button"
              class="source-chip"
              :class="{ on: activeNumber === source.number }"
              @click="emit('cite', source.indexes[0])"
            >
              <AppIcon name="document" :size="16" class="text-muted" />
              <b>{{ source.number }}</b>
              <span class="truncate">{{ source.citation.documentTitle }}<template v-if="source.citation.page != null"> · {{ pageLabel(source.citation.page) }}</template></span>
            </button>
          </li>
        </ul>
      </div>

      <!-- Time, cost, verification, details, feedback -->
      <div v-if="showMeta" class="mt-4 flex flex-wrap items-center gap-x-5 gap-y-2 text-[13px] text-muted">
        <span v-if="message.usage" class="inline-flex items-center gap-1.5">
          <AppIcon name="clock" :size="15" />{{ formatSeconds(message.usage.latencyMs, lang) }}
        </span>
        <span v-if="message.usage" class="inline-flex items-center gap-1.5">
          <AppIcon name="money" :size="15" />
          {{ formatCost(message.usage.costUsd, lang) }} ·
          <template v-if="isNoSources">{{ t('chat.answer.modelNotCalled') }}</template>
          <template v-else>{{ t('chat.answer.tokens', { n: formatInteger(totalTokens(message.usage), lang) }) }}</template>
        </span>
        <span v-if="isNoSources" class="inline-flex items-center gap-1.5">
          <AppIcon name="warning" :size="15" />{{ t('chat.answer.belowThreshold') }}
        </span>
        <template v-else-if="!isRefused">
          <span class="inline-flex items-center gap-1.5">
            <AppIcon name="check" :size="15" />{{ t('chat.answer.verified', sources.length) }}
          </span>
          <button
            type="button"
            class="inline-flex items-center gap-1 font-medium text-primary"
            :aria-expanded="open"
            @click="open = !open"
          >
            <AppIcon name="chevronRight" :size="15" class="transition" :class="open ? 'rotate-90' : ''" />
            {{ t('chat.details.toggle') }}
          </button>
        </template>
        <span class="ml-auto inline-flex gap-1" :title="t('chat.answer.feedbackSoon')">
          <button type="button" class="feedback" disabled :aria-label="`${t('chat.answer.feedbackUp')} (${t('chat.answer.feedbackSoon')})`">
            <AppIcon name="thumbUp" :size="16" />
          </button>
          <button type="button" class="feedback" disabled :aria-label="`${t('chat.answer.feedbackDown')} (${t('chat.answer.feedbackSoon')})`">
            <AppIcon name="thumbUp" :size="16" class="rotate-180" />
          </button>
        </span>
      </div>

      <AnswerDetails v-if="open && showMeta" :message="message" @cite="emit('cite', $event)" />
    </div>
  </article>
</template>

<style scoped>
.source-chip {
  display: inline-flex;
  max-width: 100%;
  align-items: center;
  gap: 8px;
  height: 40px;
  padding: 0 14px;
  border: 1px solid var(--border);
  border-radius: 8px;
  background: var(--surface-2);
  color: var(--muted);
  font-size: 13.5px;
  transition: border-color 0.15s, background 0.15s;
}
.source-chip b {
  color: var(--text);
}
.source-chip:hover {
  border-color: color-mix(in srgb, var(--mark) 70%, transparent);
}
.source-chip.on {
  border-color: var(--mark);
  background: var(--mark-soft);
  color: var(--text);
}
.feedback {
  display: grid;
  place-items: center;
  width: 28px;
  height: 28px;
  border-radius: 6px;
  color: var(--faint);
}
/* Disabled buttons swallow hover: let it reach the wrapper, which carries the tooltip. */
.feedback:disabled {
  pointer-events: none;
}
</style>
