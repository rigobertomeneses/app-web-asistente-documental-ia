<script setup lang="ts">
import { computed } from 'vue'
import { typeLabel } from '../files'

const props = defineProps<{ fileName: string; mediaType?: string; failed?: boolean }>()
const label = computed(() => typeLabel(props.fileName, props.mediaType))
</script>

<template>
  <span
    class="grid size-[50px] shrink-0 place-items-center rounded-lg text-[12px] font-bold tracking-wide"
    :class="failed ? 'bg-bad-soft text-bad' : 'bg-primary-soft text-primary'"
    aria-hidden="true"
  >
    {{ label }}
  </span>
</template>
