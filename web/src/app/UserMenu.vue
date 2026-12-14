<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { AppIcon } from '../components'
import { useAuthStore } from '../features/auth/store'

const { t, d } = useI18n()
const auth = useAuthStore()
const open = ref(false)
const root = ref<HTMLElement | null>(null)

const initials = computed(() => {
  const name = auth.user?.name ?? ''
  const parts = name.split(/\s+/).filter(Boolean)
  return ((parts[0]?.[0] ?? '') + (parts.length > 1 ? (parts[parts.length - 1]?.[0] ?? '') : '')).toUpperCase() || '?'
})

const sessionEnds = computed(() => {
  if (!auth.expiresAt) return ''
  const date = new Date(auth.expiresAt)
  return Number.isNaN(date.getTime()) ? '' : d(date, { hour: '2-digit', minute: '2-digit' })
})

function onDocumentClick(event: MouseEvent): void {
  if (open.value && root.value && !root.value.contains(event.target as Node)) open.value = false
}

onMounted(() => document.addEventListener('click', onDocumentClick))
onBeforeUnmount(() => document.removeEventListener('click', onDocumentClick))
</script>

<template>
  <div ref="root" class="relative" @keydown.esc="open = false">
    <button
      type="button"
      class="flex items-center gap-2.5 rounded-lg py-1 pr-1 pl-1.5 text-left text-[13px] hover:bg-white/5"
      :aria-label="t('nav.userMenu')"
      aria-haspopup="menu"
      :aria-expanded="open"
      @click="open = !open"
    >
      <span class="grid size-8 place-items-center rounded-full bg-[#ffd45c] text-[12.5px] font-bold text-[#1b2240]">
        {{ initials }}
      </span>
      <span class="hidden leading-tight lg:block">
        <b class="block font-semibold text-[var(--nav-strong)]">{{ auth.user?.name }}</b>
        <small class="block text-[11px] text-[var(--nav-muted)]">{{ auth.role ? t(`roles.${auth.role}`) : '' }}</small>
      </span>
    </button>
    <div
      v-if="open"
      role="menu"
      class="absolute top-full right-0 z-20 mt-2 w-64 rounded-card border border-border bg-surface p-2 text-text shadow-card"
    >
      <div class="border-b border-border px-2.5 pt-1.5 pb-2.5">
        <b class="block">{{ auth.user?.name }}</b>
        <small class="block text-faint">{{ auth.user?.email }}</small>
        <small v-if="sessionEnds" class="mt-1 flex items-center gap-1 text-faint">
          <AppIcon name="clock" :size="13" />{{ t('nav.sessionEnds', { time: sessionEnds }) }}
        </small>
      </div>
      <button
        type="button"
        role="menuitem"
        class="mt-1 flex w-full items-center gap-2 rounded-md px-2.5 py-2 text-left hover:bg-surface-2"
        @click="auth.logout('manual')"
      >
        <AppIcon name="logout" :size="16" />{{ t('nav.logout') }}
      </button>
    </div>
  </div>
</template>
