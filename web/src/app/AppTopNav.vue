<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { RouterLink, useRoute } from 'vue-router'
import { AppIcon, BrandMark, type IconName } from '../components'
import { useAuthStore, type Permission } from '../features/auth/store'
import GlobalSearch from './GlobalSearch.vue'
import LanguageSwitch from './LanguageSwitch.vue'
import ThemeToggle from './ThemeToggle.vue'
import UserMenu from './UserMenu.vue'

interface Tab {
  to: string
  label: string
  icon: IconName
  /** Route names under this tab, for the active state. */
  match: string[]
  permission?: Permission
}

const { t } = useI18n()
const route = useRoute()
const auth = useAuthStore()

const tabs = computed<Tab[]>(() =>
  (
    [
      { to: '/preguntar', label: t('nav.ask'), icon: 'chat', match: ['ask', 'conversation'] },
      { to: '/documentos', label: t('nav.documents'), icon: 'document', match: ['documents', 'document'] },
      { to: '/costo', label: t('nav.usage'), icon: 'chart', match: ['usage'], permission: 'usage.view' },
    ] satisfies Tab[]
  ).filter((tab) => !tab.permission || auth.can(tab.permission)),
)

const isActive = (tab: Tab) => tab.match.includes(String(route.name ?? ''))
</script>

<template>
  <header class="topnav">
    <RouterLink to="/preguntar" class="shrink-0 text-[var(--nav-strong)]">
      <BrandMark :size="30" inverse />
    </RouterLink>
    <nav class="tabs" :aria-label="t('nav.main')">
      <RouterLink
        v-for="tab in tabs"
        :key="tab.to"
        :to="tab.to"
        class="tab"
        :class="{ on: isActive(tab) }"
        :aria-current="isActive(tab) ? 'page' : undefined"
      >
        <AppIcon :name="tab.icon" :size="17" />
        <span class="hidden md:inline">{{ tab.label }}</span>
      </RouterLink>
    </nav>
    <GlobalSearch />
    <div class="flex items-center gap-2">
      <ThemeToggle />
      <LanguageSwitch variant="compact" />
      <UserMenu />
    </div>
  </header>
</template>

<style scoped>
.topnav {
  display: flex;
  flex: none;
  align-items: center;
  gap: 22px;
  height: 60px;
  padding: 0 24px;
  background: var(--nav-bg);
  border-bottom: 1px solid var(--nav-border);
  color: var(--nav-strong);
}
.tabs {
  display: flex;
  gap: 4px;
  height: 100%;
}
.tab {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 0 14px;
  border-top: 3px solid transparent;
  border-bottom: 3px solid transparent;
  color: var(--nav-text);
  font-size: 14px;
  white-space: nowrap;
}
.tab:hover {
  color: var(--nav-strong);
}
.tab.on {
  color: var(--nav-strong);
  font-weight: 600;
  border-bottom-color: var(--nav-tab-mark);
}
:deep(.nav-iconbtn) {
  display: grid;
  place-items: center;
  width: 34px;
  height: 34px;
  border-radius: 8px;
  background: rgba(255, 255, 255, 0.06);
  color: #dde0f2;
}
:deep(.nav-iconbtn:hover) {
  background: rgba(255, 255, 255, 0.12);
}
@media (max-width: 720px) {
  .topnav {
    gap: 12px;
    padding: 0 12px;
  }
}
</style>
