<script setup lang="ts">
withDefaults(defineProps<{ padded?: boolean; as?: string }>(), { padded: true, as: 'section' })
</script>

<template>
  <component :is="as" class="rounded-card border border-border bg-surface shadow-card" :class="padded ? 'p-5' : ''">
    <slot />
  </component>
</template>
