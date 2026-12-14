import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { configureHttp } from '../../../api/http'
import type { LoginResponse } from '../../../api/types'
import { SESSION_KEY } from '../session'
import { useAuthStore } from '../store'

const NOW = new Date('2026-12-14T10:00:00Z')

function loginResponse(role: 'owner' | 'staff', minutes = 60): LoginResponse {
  return {
    accessToken: `token-${role}`,
    expiresAt: new Date(NOW.getTime() + minutes * 60_000).toISOString(),
    user: { id: role === 'owner' ? 1 : 2, name: role === 'owner' ? 'Ana Ruiz' : 'Martín Sosa', email: `${role}@example.com`, role },
  }
}

function json(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })
}

let fetchMock: ReturnType<typeof vi.fn<typeof fetch>>

beforeEach(() => {
  vi.useFakeTimers()
  vi.setSystemTime(NOW)
  sessionStorage.clear()
  setActivePinia(createPinia())
  fetchMock = vi.fn<typeof fetch>()
  const auth = useAuthStore()
  configureHttp({
    baseUrl: 'http://api.test/api/v1',
    fetch: fetchMock,
    getToken: () => auth.token,
    getLocale: () => 'es',
    onUnauthorized: () => auth.logout('expired'),
  })
})

afterEach(() => {
  vi.useRealTimers()
})

describe('auth store', () => {
  it('logs in, keeps the session in sessionStorage and exposes the role', async () => {
    fetchMock.mockResolvedValue(json(200, loginResponse('owner')))
    const auth = useAuthStore()
    await auth.login('  owner@example.com ', 'secret')

    const [, init] = fetchMock.mock.calls[0] as [string, RequestInit]
    expect(init.body).toBe('{"email":"owner@example.com","password":"secret"}')
    expect(auth.isAuthenticated).toBe(true)
    expect(auth.role).toBe('owner')
    expect(auth.isOwner).toBe(true)
    expect(JSON.parse(sessionStorage.getItem(SESSION_KEY) ?? '{}')).toMatchObject({ accessToken: 'token-owner' })
  })

  it('gives owner the document and usage permissions and staff neither', async () => {
    const auth = useAuthStore()
    fetchMock.mockResolvedValueOnce(json(200, loginResponse('owner')))
    await auth.login('owner@example.com', 'x')
    expect(auth.can('documents.manage')).toBe(true)
    expect(auth.can('usage.view')).toBe(true)
    expect(auth.hasRole(['owner'])).toBe(true)

    fetchMock.mockResolvedValueOnce(json(200, loginResponse('staff')))
    await auth.login('staff@example.com', 'x')
    expect(auth.can('documents.manage')).toBe(false)
    expect(auth.can('usage.view')).toBe(false)
    expect(auth.hasRole(['owner'])).toBe(false)
  })

  it('rejects with invalid_credentials and stays signed out', async () => {
    fetchMock.mockResolvedValue(json(401, { message: 'Credenciales inválidas', code: 'invalid_credentials' }))
    const auth = useAuthStore()
    await expect(auth.login('owner@example.com', 'wrong')).rejects.toMatchObject({ code: 'invalid_credentials' })
    expect(auth.isAuthenticated).toBe(false)
    expect(sessionStorage.getItem(SESSION_KEY)).toBeNull()
    expect(auth.lastLogoutReason).toBeNull()
  })

  it('restores a saved session that has not expired', () => {
    sessionStorage.setItem(SESSION_KEY, JSON.stringify(loginResponse('staff', 30)))
    const auth = useAuthStore()
    expect(auth.restore()).toBe(true)
    expect(auth.isAuthenticated).toBe(true)
    expect(auth.user?.email).toBe('staff@example.com')
  })

  it('discards an expired or malformed saved session', () => {
    sessionStorage.setItem(SESSION_KEY, JSON.stringify(loginResponse('staff', -1)))
    const auth = useAuthStore()
    expect(auth.restore()).toBe(false)
    expect(auth.lastLogoutReason).toBe('expired')
    expect(sessionStorage.getItem(SESSION_KEY)).toBeNull()

    sessionStorage.setItem(SESSION_KEY, '{"accessToken":1}')
    expect(useAuthStore().restore()).toBe(false)
  })

  it('logs out by itself when the token reaches expiresAt', async () => {
    fetchMock.mockResolvedValue(json(200, loginResponse('owner', 60)))
    const auth = useAuthStore()
    await auth.login('owner@example.com', 'x')
    vi.advanceTimersByTime(59 * 60_000)
    expect(auth.isAuthenticated).toBe(true)
    vi.advanceTimersByTime(60_000)
    expect(auth.isAuthenticated).toBe(false)
    expect(auth.lastLogoutReason).toBe('expired')
    expect(sessionStorage.getItem(SESSION_KEY)).toBeNull()
  })

  it('ends the session when an authenticated request gets 401', async () => {
    fetchMock.mockResolvedValueOnce(json(200, loginResponse('owner')))
    const auth = useAuthStore()
    await auth.login('owner@example.com', 'x')
    fetchMock.mockResolvedValueOnce(json(401, { message: 'Vencido', code: 'unauthenticated' }))
    await expect(auth.refreshMe()).rejects.toMatchObject({ code: 'unauthenticated' })
    expect(auth.isAuthenticated).toBe(false)
    expect(auth.lastLogoutReason).toBe('expired')
  })

  it('refreshMe updates the user and the saved copy', async () => {
    fetchMock.mockResolvedValueOnce(json(200, loginResponse('staff')))
    const auth = useAuthStore()
    await auth.login('staff@example.com', 'x')
    fetchMock.mockResolvedValueOnce(json(200, { id: 2, name: 'Martín S.', email: 'staff@example.com', role: 'staff' }))
    await auth.refreshMe()
    expect(auth.user?.name).toBe('Martín S.')
    expect(JSON.parse(sessionStorage.getItem(SESSION_KEY) ?? '{}').user.name).toBe('Martín S.')
  })

  it('manual logout clears everything and records the reason', async () => {
    fetchMock.mockResolvedValue(json(200, loginResponse('owner')))
    const auth = useAuthStore()
    await auth.login('owner@example.com', 'x')
    auth.logout()
    expect(auth.token).toBeNull()
    expect(auth.user).toBeNull()
    expect(auth.lastLogoutReason).toBe('manual')
    expect(sessionStorage.getItem(SESSION_KEY)).toBeNull()
  })
})
