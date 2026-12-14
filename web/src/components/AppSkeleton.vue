<script setup lang="ts">
// Placeholder lines while a list or a card loads. Widths vary so it does not look like a table.
withDefaults(defineProps<{ lines?: number; height?: string }>(), { lines: 3, height: '10px' })
const widths = ['100%', '82%', '64%', '90%', '72%']
</script>

<template>
  <div class="flex flex-col gap-3" aria-hidden="true">
    <span
      v-for="n in lines"
      :key="n"
      class="block animate-pulse rounded bg-border"
      :style="{ height, width: widths[(n - 1) % widths.length] }"
    />
  </div>
</template>
