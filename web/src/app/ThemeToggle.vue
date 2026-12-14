<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { AppIcon } from '../components'
import { useTheme } from '../theme'

withDefaults(defineProps<{ tone?: 'nav' | 'paper' }>(), { tone: 'nav' })
const { t } = useI18n()
const { isDark, toggleTheme } = useTheme()
</script>

<template>
  <button
    type="button"
    :class="tone === 'nav' ? 'nav-iconbtn' : 'grid size-7 place-items-center rounded-full border border-border bg-surface text-muted hover:text-text'"
    :title="isDark ? t('nav.themeToLight') : t('nav.themeToDark')"
    :aria-label="isDark ? t('nav.themeToLight') : t('nav.themeToDark')"
    @click="toggleTheme"
  >
    <AppIcon :name="isDark ? 'moon' : 'sun'" :size="tone === 'nav' ? 17 : 14" />
  </button>
</template>
