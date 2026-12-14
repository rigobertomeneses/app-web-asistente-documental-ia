<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { AppIcon } from '../components'

// Ctrl K (⌘ K on Mac) focuses the box from anywhere; Enter opens Documentos filtered by the text.
// Searching inside conversations is left to the chat task, which can read the same `q`.
const { t } = useI18n()
const router = useRouter()
const input = ref<HTMLInputElement | null>(null)
const text = ref('')

function onKeydown(event: KeyboardEvent): void {
  if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
    event.preventDefault()
    input.value?.focus()
    input.value?.select()
  }
}

function submit(): void {
  const q = text.value.trim()
  if (!q) return
  void router.push({ name: 'documents', query: { q } })
  input.value?.blur()
}

function onEscape(): void {
  text.value = ''
  input.value?.blur()
}

onMounted(() => window.addEventListener('keydown', onKeydown))
onBeforeUnmount(() => window.removeEventListener('keydown', onKeydown))
</script>

<template>
  <form role="search" class="nav-search" @submit.prevent="submit">
    <AppIcon name="search" :size="16" />
    <input
      ref="input"
      v-model="text"
      type="search"
      :placeholder="t('nav.search')"
      :aria-label="t('nav.search')"
      aria-keyshortcuts="Control+K Meta+K"
      @keydown.esc="onEscape"
    />
    <kbd>{{ t('nav.searchShortcut') }}</kbd>
  </form>
</template>

<style scoped>
.nav-search {
  display: flex;
  flex: 1;
  align-items: center;
  gap: 10px;
  max-width: 460px;
  min-width: 0;
  height: 36px;
  margin-left: auto;
  padding: 0 12px;
  border-radius: 8px;
  background: rgba(255, 255, 255, 0.08);
  color: var(--nav-muted);
  font-size: 13px;
}
.nav-search:focus-within {
  background: rgba(255, 255, 255, 0.14);
  outline: 2px solid var(--nav-tab-mark);
  outline-offset: 0;
}
input {
  flex: 1;
  min-width: 0;
  background: transparent;
  color: var(--nav-strong);
  outline: none;
}
input::placeholder {
  color: var(--nav-muted);
}
input::-webkit-search-cancel-button {
  display: none;
}
kbd {
  padding: 2px 6px;
  border-radius: 4px;
  background: rgba(255, 255, 255, 0.12);
  color: #dde0f2;
  font: 600 11px var(--font-sans);
  white-space: nowrap;
}
@media (max-width: 900px) {
  kbd {
    display: none;
  }
}
</style>
