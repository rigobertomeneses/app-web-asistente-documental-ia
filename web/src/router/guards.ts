import type { RouteLocationNormalized, RouteLocationRaw } from 'vue-router'
import type { Role } from '../api/types'
import { HOME_ROUTE, LOGIN_ROUTE } from './routes'

export interface GuardSession {
  isAuthenticated: boolean
  hasRole: (roles: readonly Role[]) => boolean
  /** Set when the session just ended on its own; the sign-in page explains it. */
  expired?: boolean
}

/**
 * Pure decision, kept apart from the router so it reads (and tests) as a table:
 * - private page without a session → sign-in, remembering where the person was going;
 * - sign-in page with a session → home (or the remembered page);
 * - page limited to a role the user lacks → home.
 */
export function resolveNavigation(to: RouteLocationNormalized, session: GuardSession): true | RouteLocationRaw {
  const isPublic = to.matched.some((record) => record.meta.public)

  if (!isPublic && !session.isAuthenticated) {
    const query: Record<string, string> = {}
    if (to.fullPath !== '/' && to.name !== HOME_ROUTE) query.redirect = to.fullPath
    if (session.expired) query.motivo = 'vencida'
    return { name: LOGIN_ROUTE, query }
  }

  if (to.name === LOGIN_ROUTE && session.isAuthenticated) {
    return safeRedirect(to.query.redirect) ?? { name: HOME_ROUTE }
  }

  const roles = to.matched.flatMap((record) => record.meta.roles ?? [])
  if (roles.length > 0 && !session.hasRole(roles)) return { name: HOME_ROUTE }

  return true
}

/** Only same-app paths: never an absolute URL from the query string. */
export function safeRedirect(value: unknown): string | null {
  if (typeof value !== 'string') return null
  if (!value.startsWith('/') || value.startsWith('//') || value.startsWith('/ingresar')) return null
  return value
}
