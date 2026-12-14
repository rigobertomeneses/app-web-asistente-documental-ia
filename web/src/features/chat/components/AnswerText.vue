<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { answerParagraphs, type ChatCitation } from '../citations'

const props = defineProps<{
  text: string
  citations: ChatCitation[]
  /** Number of the source open in the side panel, to mark its chips. */
  activeNumber?: number | null
  streaming?: boolean
}>()
const emit = defineEmits<{ cite: [index: number] }>()
const { t } = useI18n()

const paragraphs = computed(() => answerParagraphs(props.text, props.citations))
const titleOf = (index: number) => props.citations[index]?.documentTitle ?? ''
</script>

<template>
  <div class="answer-text flex flex-col gap-3 text-[15px] leading-relaxed text-text">
    <p v-for="(paragraph, p) in paragraphs" :key="p">
      <template v-for="(piece, i) in paragraph" :key="i">
        <strong v-if="piece.kind === 'text' && piece.bold" class="font-semibold">{{ piece.text }}</strong>
        <template v-else-if="piece.kind === 'text'">{{ piece.text }}</template>
        <br v-else-if="piece.kind === 'line'" />
        <button
          v-else-if="piece.kind === 'cite'"
          type="button"
          class="cite-chip"
          :class="{ on: activeNumber === piece.number }"
          :aria-label="t('chat.answer.cite', { n: piece.number, title: titleOf(piece.index) })"
          :title="titleOf(piece.index)"
          @click="emit('cite', piece.index)"
        >
          {{ piece.number }}
        </button>
      </template>
      <span v-if="streaming && p === paragraphs.length - 1" class="caret" aria-hidden="true" />
    </p>
  </div>
</template>

<style scoped>
.cite-chip {
  display: inline-grid;
  place-items: center;
  min-width: 22px;
  height: 20px;
  margin: 0 3px;
  padding: 0 6px;
  border: 1px solid color-mix(in srgb, var(--mark) 70%, transparent);
  border-radius: 6px;
  background: var(--mark-soft);
  color: var(--text);
  font-size: 12px;
  font-weight: 700;
  line-height: 1;
  vertical-align: 2px;
  transition: background 0.15s;
}
.cite-chip:hover,
.cite-chip.on {
  background: var(--mark);
  border-color: var(--mark);
  color: #1b2240;
}
.caret {
  display: inline-block;
  width: 9px;
  height: 1.1em;
  margin-left: 2px;
  vertical-align: -3px;
  background: var(--primary);
  animation: blink 1s steps(2, start) infinite;
}
@keyframes blink {
  to {
    visibility: hidden;
  }
}
@media (prefers-reduced-motion: reduce) {
  .caret {
    animation: none;
  }
}
</style>
