<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import type { Locale } from '../api/types'
import { AppChip } from '../components'
import { LOCALES, setLocale } from '../i18n'

// `chips`: ES / EN side by side (sign-in). `compact`: one button that toggles (top bar).
withDefaults(defineProps<{ variant?: 'chips' | 'compact' }>(), { variant: 'chips' })
const { t, locale } = useI18n()
const current = computed(() => locale.value as Locale)
const other = computed<Locale>(() => (current.value === 'es' ? 'en' : 'es'))
</script>

<template>
  <div v-if="variant === 'chips'" class="flex gap-1.5" role="group" :aria-label="t('nav.language')">
    <AppChip
      v-for="code in LOCALES"
      :key="code"
      as="button"
      :active="code === current"
      :lang="code"
      :title="t(`languages.${code}`)"
      @click="setLocale(code)"
    >
      {{ code.toUpperCase() }}
    </AppChip>
  </div>
  <button
    v-else
    type="button"
    class="nav-iconbtn text-xs font-bold"
    :title="t('nav.switchTo', { language: t(`languages.${other}`) })"
    :aria-label="t('nav.switchTo', { language: t(`languages.${other}`) })"
    @click="setLocale(other)"
  >
    {{ current.toUpperCase() }}
  </button>
</template>
