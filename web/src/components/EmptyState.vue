<script setup lang="ts">
import AppIcon from './AppIcon.vue'
import type { IconName } from './icons'

withDefaults(defineProps<{ icon?: IconName; title: string; description?: string }>(), { icon: 'inbox' })
</script>

<template>
  <div class="flex flex-col items-center gap-3 px-6 py-12 text-center">
    <span class="grid size-12 place-items-center rounded-xl bg-primary-soft text-primary">
      <AppIcon :name="icon" :size="22" />
    </span>
    <h2 class="text-lg">{{ title }}</h2>
    <p v-if="description" class="max-w-md text-muted">{{ description }}</p>
    <div v-if="$slots.default" class="mt-1 flex gap-2"><slot /></div>
  </div>
</template>
