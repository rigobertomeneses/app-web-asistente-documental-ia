import { isApiError } from '../api/errors'
import { i18n } from './index'

/**
 * Text to show for a failed request: the translation of its `code` when there is one, so the
 * panel never shows the server's raw message for a known code; the server message otherwise.
 */
export function errorMessage(error: unknown): string {
  const { t, te } = i18n.global
  if (isApiError(error)) {
    const key = `errors.${error.code}`
    if (te(key)) return t(key)
    if (error.message) return error.message
  }
  return t('errors.generic')
}
