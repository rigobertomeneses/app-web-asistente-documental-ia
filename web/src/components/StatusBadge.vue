<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import type { DocumentStatus } from '../api/types'
import AppIcon from './AppIcon.vue'
import type { IconName } from './icons'

export type BadgeTone = 'ok' | 'warn' | 'bad' | 'primary' | 'neutral'

const props = defineProps<{ status?: DocumentStatus; tone?: BadgeTone; icon?: IconName }>()
const { t } = useI18n()

const byStatus: Record<DocumentStatus, { tone: BadgeTone; icon: IconName }> = {
  ready: { tone: 'ok', icon: 'check' },
  processing: { tone: 'warn', icon: 'refresh' },
  failed: { tone: 'bad', icon: 'warning' },
}

const tones: Record<BadgeTone, string> = {
  ok: 'bg-ok-soft text-ok',
  warn: 'bg-warn-soft text-warn',
  bad: 'bg-bad-soft text-bad',
  primary: 'bg-primary-soft text-primary',
  neutral: 'bg-surface-2 text-muted',
}

const resolved = computed(() => {
  const fromStatus = props.status ? byStatus[props.status] : undefined
  return { tone: props.tone ?? fromStatus?.tone ?? 'neutral', icon: props.icon ?? fromStatus?.icon }
})
</script>

<template>
  <span class="inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-xs font-semibold" :class="tones[resolved.tone]">
    <AppIcon v-if="resolved.icon" :name="resolved.icon" :size="13" :class="status === 'processing' ? 'animate-spin [animation-duration:2s]' : ''" />
    <slot>{{ status ? t(`status.${status}`) : '' }}</slot>
  </span>
</template>
