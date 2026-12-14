import { createI18n } from 'vue-i18n'
import type { Locale } from '../api/types'
import en from './locales/en'
import es from './locales/es'

export const LOCALES: readonly Locale[] = ['es', 'en']
export const DEFAULT_LOCALE: Locale = 'es'
const STORAGE_KEY = 'folio.locale'

function readStoredLocale(): Locale {
  try {
    const stored = localStorage.getItem(STORAGE_KEY)
    if (stored && (LOCALES as readonly string[]).includes(stored)) return stored as Locale
  } catch {
    // storage blocked: fall back to the default
  }
  // Spanish is the default on purpose (portfolio rule), whatever the browser language is.
  return DEFAULT_LOCALE
}

export const i18n = createI18n({
  legacy: false,
  locale: readStoredLocale(),
  fallbackLocale: DEFAULT_LOCALE,
  // Messages are vue-i18n syntax: a literal «@» is written {'@'} (plain @ starts a linked message).
  messages: { es, en },
  missingWarn: false,
  fallbackWarn: false,
})

export function getLocale(): Locale {
  return i18n.global.locale.value as Locale
}

export function setLocale(locale: Locale): void {
  i18n.global.locale.value = locale
  try {
    localStorage.setItem(STORAGE_KEY, locale)
  } catch {
    // not persisted; the choice still applies to this tab
  }
  if (typeof document !== 'undefined') document.documentElement.lang = locale
}

/**
 * Pattern for feature folders: keep `es` and `en` messages next to the feature and register them
 * once, under a namespace, from the feature's entry module. Example (features/chat/i18n.ts):
 *
 *   registerMessages('chat', { es: { send: 'Enviar' }, en: { send: 'Send' } })
 *   // then t('chat.send') anywhere
 */
export function registerMessages<T extends Record<string, unknown>>(
  namespace: string,
  messages: { es: T; en: NoInfer<T> },
): void {
  for (const locale of LOCALES) {
    i18n.global.mergeLocaleMessage(locale, { [namespace]: messages[locale] })
  }
}
