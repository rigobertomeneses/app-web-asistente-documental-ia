<script setup lang="ts">
import { computed } from 'vue'
import AppIcon from './AppIcon.vue'
import AppSpinner from './AppSpinner.vue'
import type { IconName } from './icons'

const props = withDefaults(
  defineProps<{
    variant?: 'primary' | 'secondary' | 'ghost' | 'danger'
    size?: 'sm' | 'md' | 'lg'
    type?: 'button' | 'submit' | 'reset'
    icon?: IconName
    iconRight?: IconName
    block?: boolean
    loading?: boolean
    disabled?: boolean
  }>(),
  { variant: 'secondary', size: 'md', type: 'button' },
)

const variants = {
  primary: 'bg-primary border-primary text-primary-ink hover:brightness-110',
  secondary: 'bg-surface border-border text-text hover:bg-surface-2',
  ghost: 'bg-transparent border-transparent text-text hover:bg-surface-2',
  danger: 'bg-surface border-bad text-bad hover:bg-bad-soft',
} as const

const sizes = {
  sm: 'h-8 px-2.5 text-[13px] gap-1.5',
  md: 'h-[38px] px-3.5 text-[13.5px] gap-2',
  lg: 'h-11 px-4 text-[14.5px] gap-2',
} as const

const classes = computed(() => [
  'inline-flex items-center justify-center rounded-lg border font-medium transition',
  'disabled:opacity-60',
  variants[props.variant],
  sizes[props.size],
  props.block ? 'w-full' : '',
])
</script>

<template>
  <button :type="type" :class="classes" :disabled="disabled || loading" :aria-busy="loading || undefined">
    <AppSpinner v-if="loading" :size="16" />
    <AppIcon v-else-if="icon" :name="icon" :size="size === 'sm' ? 15 : 17" />
    <slot />
    <AppIcon v-if="iconRight && !loading" :name="iconRight" :size="size === 'sm' ? 15 : 17" />
  </button>
</template>
