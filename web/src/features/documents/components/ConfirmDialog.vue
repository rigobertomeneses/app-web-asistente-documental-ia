<script setup lang="ts">
import { nextTick, onBeforeUnmount, ref, useId, watch } from 'vue'
import { AppButton, AppIcon } from '@/components'

// Modal confirmation for destructive actions (instead of window.confirm): focus goes to «Cancel»,
// Tab stays inside, Escape and the backdrop cancel, and focus returns to what opened it.
const props = defineProps<{
  open: boolean
  title: string
  body?: string
  confirmLabel: string
  cancelLabel: string
  busy?: boolean
  error?: string | null
}>()
const emit = defineEmits<{ confirm: []; cancel: [] }>()

const id = useId()
const dialog = ref<HTMLElement | null>(null)
let returnFocus: HTMLElement | null = null

function focusables(): HTMLElement[] {
  return Array.from(dialog.value?.querySelectorAll<HTMLElement>('button:not([disabled])') ?? [])
}

watch(
  () => props.open,
  async (open) => {
    if (open) {
      returnFocus = document.activeElement instanceof HTMLElement ? document.activeElement : null
      await nextTick()
      focusables()[0]?.focus()
    } else {
      returnFocus?.focus()
      returnFocus = null
    }
  },
  { immediate: true },
)

onBeforeUnmount(() => returnFocus?.focus())

function cancel(): void {
  if (!props.busy) emit('cancel')
}

function onKeydown(event: KeyboardEvent): void {
  if (event.key === 'Escape') {
    event.preventDefault()
    cancel()
    return
  }
  if (event.key !== 'Tab') return
  const items = focusables()
  if (items.length === 0) return
  const first = items[0]
  const last = items[items.length - 1]
  if (event.shiftKey && document.activeElement === first) {
    event.preventDefault()
    last.focus()
  } else if (!event.shiftKey && document.activeElement === last) {
    event.preventDefault()
    first.focus()
  }
}
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="fixed inset-0 z-50 grid place-items-center p-4" @keydown="onKeydown">
      <div class="absolute inset-0 bg-black/40" aria-hidden="true" @click="cancel" />
      <div
        ref="dialog"
        role="alertdialog"
        aria-modal="true"
        :aria-labelledby="`${id}-title`"
        :aria-describedby="body ? `${id}-body` : undefined"
        class="relative w-full max-w-md rounded-card border border-border bg-surface p-6 shadow-card"
      >
        <div class="flex gap-4">
          <span class="grid size-10 shrink-0 place-items-center rounded-xl bg-bad-soft text-bad">
            <AppIcon name="trash" :size="19" />
          </span>
          <div class="min-w-0">
            <h2 :id="`${id}-title`" class="text-lg leading-snug break-words">{{ title }}</h2>
            <p v-if="body" :id="`${id}-body`" class="mt-1.5 text-muted">{{ body }}</p>
            <p v-if="error" role="alert" class="mt-3 rounded-lg bg-bad-soft px-3 py-2 text-[13px] text-bad">{{ error }}</p>
          </div>
        </div>
        <div class="mt-6 flex justify-end gap-2">
          <AppButton :disabled="busy" @click="cancel">{{ cancelLabel }}</AppButton>
          <AppButton variant="danger" icon="trash" :loading="busy" @click="emit('confirm')">{{ confirmLabel }}</AppButton>
        </div>
      </div>
    </div>
  </Teleport>
</template>
