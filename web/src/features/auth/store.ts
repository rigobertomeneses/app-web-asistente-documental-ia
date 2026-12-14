import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { authApi } from '../../api/endpoints'
import type { Role, User } from '../../api/types'
import { clearSession, isExpired, readSession, writeSession } from './session'

/** Why the session ended; the sign-in page shows a line for each. */
export type LogoutReason = 'manual' | 'expired'

/** Actions that depend on the role. The API checks the same rules; this only drives the UI. */
export type Permission = 'documents.manage' | 'usage.view'

const permissionsByRole: Record<Role, readonly Permission[]> = {
  owner: ['documents.manage', 'usage.view'],
  staff: [],
}

export const useAuthStore = defineStore('auth', () => {
  const token = ref<string | null>(null)
  const expiresAt = ref<string | null>(null)
  const user = ref<User | null>(null)
  const lastLogoutReason = ref<LogoutReason | null>(null)
  let expiryTimer: ReturnType<typeof setTimeout> | undefined

  const isAuthenticated = computed(() => token.value !== null && user.value !== null && !isExpired(expiresAt.value))
  const role = computed<Role | null>(() => user.value?.role ?? null)
  const isOwner = computed(() => role.value === 'owner')

  function can(permission: Permission): boolean {
    return role.value !== null && permissionsByRole[role.value].includes(permission)
  }

  function hasRole(roles: readonly Role[]): boolean {
    return role.value !== null && roles.includes(role.value)
  }

  function scheduleExpiry(): void {
    if (expiryTimer) clearTimeout(expiryTimer)
    expiryTimer = undefined
    if (!expiresAt.value) return
    const ms = Date.parse(expiresAt.value) - Date.now()
    if (Number.isNaN(ms)) return
    // setTimeout caps at ~24.8 days; tokens last 60 minutes, so this is only a guard.
    expiryTimer = setTimeout(() => logout('expired'), Math.min(Math.max(ms, 0), 2_147_000_000))
  }

  function setSession(accessToken: string, expiry: string, who: User): void {
    token.value = accessToken
    expiresAt.value = expiry
    user.value = who
    lastLogoutReason.value = null
    writeSession({ accessToken, expiresAt: expiry, user: who })
    scheduleExpiry()
  }

  /** Reads the session saved in this tab. Returns false (and clears it) when it already expired. */
  function restore(): boolean {
    const saved = readSession()
    if (!saved) return false
    if (isExpired(saved.expiresAt)) {
      clearSession()
      lastLogoutReason.value = 'expired'
      return false
    }
    token.value = saved.accessToken
    expiresAt.value = saved.expiresAt
    user.value = saved.user
    scheduleExpiry()
    return true
  }

  /** POST /auth/login. Rejects with ApiError (invalid_credentials, validation_failed...). */
  async function login(email: string, password: string): Promise<User> {
    const response = await authApi.login({ email: email.trim(), password })
    setSession(response.accessToken, response.expiresAt, response.user)
    return response.user
  }

  /** GET /me: refresh name and role. A 401 ends the session through the HTTP client. */
  async function refreshMe(): Promise<void> {
    if (!token.value) return
    const me = await authApi.me()
    user.value = me
    if (token.value && expiresAt.value) writeSession({ accessToken: token.value, expiresAt: expiresAt.value, user: me })
  }

  /** Local only: the API has no logout endpoint (the JWT just expires). */
  function logout(reason: LogoutReason = 'manual'): void {
    if (expiryTimer) clearTimeout(expiryTimer)
    expiryTimer = undefined
    token.value = null
    expiresAt.value = null
    user.value = null
    lastLogoutReason.value = reason
    clearSession()
  }

  return {
    token,
    expiresAt,
    user,
    lastLogoutReason,
    isAuthenticated,
    role,
    isOwner,
    can,
    hasRole,
    restore,
    login,
    refreshMe,
    logout,
  }
})
