import type { User } from '../../api/types'

/** What survives a reload: sessionStorage, so it ends with the tab. */
export interface StoredSession {
  accessToken: string
  expiresAt: string
  user: User
}

export const SESSION_KEY = 'folio.session'

function isStoredSession(value: unknown): value is StoredSession {
  if (typeof value !== 'object' || value === null) return false
  const s = value as Record<string, unknown>
  const user = s.user as Record<string, unknown> | undefined
  return (
    typeof s.accessToken === 'string' &&
    typeof s.expiresAt === 'string' &&
    typeof user === 'object' &&
    user !== null &&
    typeof user.id === 'number' &&
    (user.role === 'owner' || user.role === 'staff')
  )
}

export function readSession(storage: Storage = sessionStorage): StoredSession | null {
  try {
    const raw = storage.getItem(SESSION_KEY)
    if (!raw) return null
    const parsed: unknown = JSON.parse(raw)
    return isStoredSession(parsed) ? parsed : null
  } catch {
    return null
  }
}

export function writeSession(session: StoredSession, storage: Storage = sessionStorage): void {
  try {
    storage.setItem(SESSION_KEY, JSON.stringify(session))
  } catch {
    // storage blocked: the session lives in memory only
  }
}

export function clearSession(storage: Storage = sessionStorage): void {
  try {
    storage.removeItem(SESSION_KEY)
  } catch {
    // nothing to clear
  }
}

/** True when the token is past its expiry (or the date cannot be read). */
export function isExpired(expiresAt: string | null, now: number = Date.now()): boolean {
  if (!expiresAt) return true
  const time = Date.parse(expiresAt)
  return Number.isNaN(time) || time <= now
}
