import { createRouter, createWebHistory } from 'vue-router'
import { useAuthStore } from '../features/auth/store'
import { i18n } from '../i18n'
import { resolveNavigation } from './guards'
import { routes } from './routes'

export { HOME_ROUTE, LOGIN_ROUTE } from './routes'

export const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes,
  scrollBehavior: () => ({ top: 0 }),
})

router.beforeEach((to) => {
  const auth = useAuthStore()
  return resolveNavigation(to, {
    isAuthenticated: auth.isAuthenticated,
    hasRole: auth.hasRole,
    expired: auth.lastLogoutReason === 'expired',
  })
})

router.afterEach((to) => {
  const key = [...to.matched].reverse().find((record) => record.meta.title)?.meta.title
  const name = i18n.global.t('app.name')
  document.title = key ? `${i18n.global.t(key)} · ${name}` : name
})
