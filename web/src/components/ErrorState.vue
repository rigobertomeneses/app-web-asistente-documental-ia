<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '../i18n/errors'
import AppButton from './AppButton.vue'
import AppIcon from './AppIcon.vue'

// Pass the caught error: the text comes from its code (translated), never a stack trace.
const props = defineProps<{ error?: unknown; title?: string; message?: string; retryable?: boolean }>()
defineEmits<{ retry: [] }>()
const { t } = useI18n()
const text = computed(() => props.message ?? errorMessage(props.error))
</script>

<template>
  <div role="alert" class="flex flex-col items-center gap-3 px-6 py-12 text-center">
    <span class="grid size-12 place-items-center rounded-xl bg-bad-soft text-bad">
      <AppIcon name="warning" :size="22" />
    </span>
    <h2 class="text-lg">{{ title ?? t('states.errorTitle') }}</h2>
    <p class="max-w-md text-muted">{{ text }}</p>
    <AppButton v-if="retryable !== false" icon="refresh" @click="$emit('retry')">{{ t('states.retry') }}</AppButton>
  </div>
</template>
