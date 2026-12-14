<script setup lang="ts">
import { useI18n } from 'vue-i18n'

// The mark: a folded page with a highlighter stroke (docs/design/README.md).
withDefaults(defineProps<{ size?: number; inverse?: boolean }>(), { size: 34 })
const { t } = useI18n()
</script>

<template>
  <div class="flex items-center gap-2.5">
    <span class="brand-logo" :style="{ width: `${size}px`, height: `${size}px` }" aria-hidden="true" />
    <div class="leading-tight">
      <b class="block font-serif text-[20px] font-semibold">{{ t('app.name') }}</b>
      <small class="block text-[11px]" :class="inverse ? 'text-[var(--nav-muted)]' : 'text-faint'">{{ t('app.studio') }}</small>
    </div>
  </div>
</template>

<style scoped>
.brand-logo {
  position: relative;
  display: block;
  flex: none;
  overflow: hidden;
  border-radius: 9px;
  background: var(--primary);
}
.dark .brand-logo {
  background: #3c4bc5;
}
.brand-logo::before {
  content: '';
  position: absolute;
  top: 0;
  right: 0;
  border-style: solid;
  border-width: 0 12px 12px 0;
  border-color: transparent var(--bg) transparent transparent;
}
.brand-logo::after {
  content: '';
  position: absolute;
  left: 24%;
  right: 35%;
  bottom: 26%;
  height: 15%;
  border-radius: 2px;
  background: var(--mark);
}
</style>
