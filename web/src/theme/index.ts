import { computed, ref } from 'vue'

export type Theme = 'light' | 'dark'
const STORAGE_KEY = 'folio.theme'

function systemTheme(): Theme {
  if (typeof window === 'undefined' || !window.matchMedia) return 'light'
  return window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light'
}

function storedTheme(): Theme | null {
  try {
    const value = localStorage.getItem(STORAGE_KEY)
    return value === 'light' || value === 'dark' ? value : null
  } catch {
    return null
  }
}

// Module-level state: one theme for the whole app.
const theme = ref<Theme>(storedTheme() ?? systemTheme())

function apply(value: Theme): void {
  if (typeof document === 'undefined') return
  document.documentElement.classList.toggle('dark', value === 'dark')
}

/** Apply the saved theme (or the system one) before the first paint. Called from main.ts. */
export function initTheme(): void {
  apply(theme.value)
  // Follow the system while the person has not chosen a theme in the panel.
  if (typeof window !== 'undefined' && window.matchMedia) {
    window.matchMedia('(prefers-color-scheme: dark)').addEventListener('change', (event) => {
      if (storedTheme()) return
      theme.value = event.matches ? 'dark' : 'light'
      apply(theme.value)
    })
  }
}

export function useTheme() {
  function setTheme(value: Theme): void {
    theme.value = value
    apply(value)
    try {
      localStorage.setItem(STORAGE_KEY, value)
    } catch {
      // not persisted
    }
  }
  return {
    theme: computed(() => theme.value),
    isDark: computed(() => theme.value === 'dark'),
    setTheme,
    toggleTheme: () => setTheme(theme.value === 'dark' ? 'light' : 'dark'),
  }
}
