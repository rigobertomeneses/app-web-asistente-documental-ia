<script setup lang="ts">
import AppIcon from './AppIcon.vue'
import type { IconName } from './icons'

// A chip is a button when it can be pressed (language, filters) and a span otherwise.
withDefaults(defineProps<{ active?: boolean; icon?: IconName; as?: 'span' | 'button' }>(), { as: 'span' })
</script>

<template>
  <component
    :is="as"
    :type="as === 'button' ? 'button' : undefined"
    :aria-pressed="as === 'button' ? active : undefined"
    class="inline-flex h-7 items-center gap-1.5 rounded-full border px-2.5 text-xs transition"
    :class="active ? 'border-primary bg-primary-soft text-primary' : 'border-border bg-surface text-muted hover:text-text'"
  >
    <AppIcon v-if="icon" :name="icon" :size="14" />
    <slot />
  </component>
</template>
