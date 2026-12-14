<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'
import { AppButton, AppIcon } from '@/components'
import { errorMessage } from '@/i18n/errors'
import { MAX_QUESTION_LENGTH } from '../store'

const draft = defineModel<string>({ required: true })
const props = defineProps<{
  streaming: boolean
  /** Documents ready to answer from; null while unknown. */
  readyDocuments: number | null
  /** A question the API rejected before storing it. */
  error?: unknown
}>()
const emit = defineEmits<{ send: []; stop: [] }>()
const { t } = useI18n()
const field = ref<HTMLTextAreaElement | null>(null)

const length = computed(() => draft.value.trim().length)
const tooLong = computed(() => length.value > MAX_QUESTION_LENGTH)
const canSend = computed(() => !props.streaming && length.value > 0 && !tooLong.value)

function onKeydown(event: KeyboardEvent): void {
  if (event.key !== 'Enter' || event.shiftKey || event.isComposing) return
  event.preventDefault()
  if (canSend.value) emit('send')
}

function resize(): void {
  const el = field.value
  if (!el) return
  el.style.height = 'auto'
  el.style.height = `${Math.min(el.scrollHeight, 200)}px`
}
watch(draft, () => nextTick(resize))

defineExpose({ focus: () => field.value?.focus() })
</script>

<template>
  <div class="mx-auto w-full max-w-[1030px]">
    <p v-if="error" role="alert" class="mb-2 flex items-start gap-2 rounded-lg bg-bad-soft px-3 py-2 text-[13.5px] text-bad">
      <AppIcon name="warning" :size="16" class="mt-0.5" />
      <span>{{ t('chat.composer.notSent') }} {{ errorMessage(error) }}</span>
    </p>
    <form class="rounded-card border border-border bg-surface-2 px-5 pt-4 pb-3 shadow-card" @submit.prevent="canSend && emit('send')">
      <label for="chat-question" class="sr-only">{{ t('chat.composer.label') }}</label>
      <textarea
        id="chat-question"
        ref="field"
        v-model="draft"
        rows="2"
        :placeholder="t('chat.composer.placeholder')"
        :aria-describedby="tooLong ? 'chat-question-length' : 'chat-question-hint'"
        :aria-invalid="tooLong || undefined"
        class="block max-h-[200px] w-full resize-none bg-transparent text-[15px] text-text outline-none placeholder:text-faint"
        @keydown="onKeydown"
      />
      <div class="mt-2 flex flex-wrap items-center gap-3">
        <RouterLink
          :to="{ name: 'documents' }"
          class="inline-flex h-9 items-center gap-2 rounded-full border border-border bg-surface px-3.5 text-[13.5px] text-muted hover:text-text"
        >
          <AppIcon name="document" :size="16" />
          {{ readyDocuments === null ? '…' : t('chat.composer.documents', readyDocuments) }}
        </RouterLink>
        <p v-if="tooLong" id="chat-question-length" class="text-[12.5px] text-bad">
          {{ t('chat.composer.tooLong', { count: length, max: MAX_QUESTION_LENGTH }) }}
        </p>
        <span id="chat-question-hint" class="ml-auto hidden text-[12.5px] text-faint sm:inline" :title="t('chat.composer.enterHint')">
          {{ t('chat.composer.enter') }} ↵
        </span>
        <AppButton v-if="streaming" size="lg" variant="danger" icon="stop" class="ml-auto sm:ml-0" @click="emit('stop')">
          {{ t('chat.composer.stop') }}
        </AppButton>
        <AppButton v-else type="submit" size="lg" variant="primary" icon-right="arrowRight" class="ml-auto sm:ml-0" :disabled="!canSend">
          {{ t('chat.composer.send') }}
        </AppButton>
      </div>
    </form>
    <p class="mt-2.5 text-center text-[12.5px] text-faint">{{ t('chat.composer.disclaimer') }}</p>
  </div>
</template>
