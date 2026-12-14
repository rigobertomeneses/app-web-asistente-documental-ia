<script setup lang="ts">
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { AppIcon } from '@/components'
import { ACCEPT_ATTRIBUTE } from '../files'

// Drop target and file picker in one: the whole box is a button that opens the picker, and files
// dropped on it go the same way. The page validates and uploads them.
const emit = defineEmits<{ files: [files: File[]] }>()
const { t } = useI18n()

const input = ref<HTMLInputElement | null>(null)
const dragging = ref(false)
let depth = 0 // dragenter/dragleave fire for every child; count them

function open(): void {
  input.value?.click()
}

defineExpose({ open })

function onPicked(event: Event): void {
  const target = event.target as HTMLInputElement
  const files = Array.from(target.files ?? [])
  target.value = '' // picking the same file again still fires change
  if (files.length > 0) emit('files', files)
}

function hasFiles(event: DragEvent): boolean {
  return Array.from(event.dataTransfer?.types ?? []).includes('Files')
}

function onDragEnter(event: DragEvent): void {
  if (!hasFiles(event)) return
  depth += 1
  dragging.value = true
}

function onDragOver(event: DragEvent): void {
  if (!hasFiles(event)) return
  if (event.dataTransfer) event.dataTransfer.dropEffect = 'copy'
}

function onDragLeave(): void {
  depth = Math.max(0, depth - 1)
  if (depth === 0) dragging.value = false
}

function onDrop(event: DragEvent): void {
  depth = 0
  dragging.value = false
  const files = Array.from(event.dataTransfer?.files ?? [])
  if (files.length > 0) emit('files', files)
}
</script>

<template>
  <div
    class="rounded-card border-2 border-dashed transition"
    :class="dragging ? 'border-primary bg-primary-soft' : 'border-primary/50 bg-primary-soft/60'"
    data-testid="upload-dropzone"
    @dragenter.prevent="onDragEnter"
    @dragover.prevent="onDragOver"
    @dragleave.prevent="onDragLeave"
    @drop.prevent="onDrop"
  >
    <button type="button" class="flex w-full items-center gap-5 px-6 py-5 text-left" @click="open">
      <span class="grid size-14 shrink-0 place-items-center rounded-full bg-surface text-primary shadow-card">
        <AppIcon name="arrowUp" :size="22" />
      </span>
      <span class="min-w-0 flex-1">
        <span class="block text-[15px] font-semibold">{{ dragging ? t('documents.drop.active') : t('documents.drop.title') }}</span>
        <span class="mt-0.5 block text-[13.5px] text-muted">
          {{ t('documents.drop.body') }}
          <span class="font-medium text-primary underline underline-offset-2">{{ t('documents.drop.pick') }}</span>
        </span>
      </span>
      <span class="hidden shrink-0 rounded-full border border-border bg-surface px-3 py-1 text-[13px] text-muted sm:inline">
        {{ t('documents.drop.ownerOnly') }}
      </span>
    </button>
    <input
      ref="input"
      type="file"
      class="sr-only"
      multiple
      :accept="ACCEPT_ATTRIBUTE"
      :aria-label="t('documents.drop.inputLabel')"
      tabindex="-1"
      @change="onPicked"
    />
  </div>
</template>
