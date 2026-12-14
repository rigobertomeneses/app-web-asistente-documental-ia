import { watch } from 'vue'
import type { Router } from 'vue-router'
import { configureHttp } from '../api/http'
import { useAuthStore } from '../features/auth/store'
import { getLocale } from '../i18n'
import { LOGIN_ROUTE } from '../router/routes'

/**
 * Connects the session to the HTTP client and the router. Runs after Pinia is installed and before
 * the router, so the first navigation already sees the restored session.
 */
export function installSession(router: Router): void {
  const auth = useAuthStore()
  auth.restore()

  configureHttp({
    getToken: () => auth.token,
    getLocale,
    // Any 401 on an authenticated request: the token expired or was revoked.
    onUnauthorized: () => {
      if (auth.token) auth.logout('expired')
    },
  })

  // However the session ends (menu, expiry timer, a 401), leave the private pages.
  watch(
    () => auth.token,
    (token, previous) => {
      if (token || !previous) return
      const current = router.currentRoute.value
      if (current.matched.some((record) => record.meta.public)) return
      const query: Record<string, string> = {}
      if (auth.lastLogoutReason === 'expired') {
        query.motivo = 'vencida'
        query.redirect = current.fullPath
      }
      void router.replace({ name: LOGIN_ROUTE, query })
    },
  )

  document.documentElement.lang = getLocale()
}
