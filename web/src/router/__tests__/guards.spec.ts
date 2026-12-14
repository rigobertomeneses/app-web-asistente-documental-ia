import { describe, expect, it } from 'vitest'
import type { RouteLocationNormalized, RouteRecordNormalized } from 'vue-router'
import type { Role } from '../../api/types'
import { resolveNavigation, safeRedirect } from '../guards'

function route(name: string, fullPath: string, meta: RouteRecordNormalized['meta'] = {}, query = {}): RouteLocationNormalized {
  return { name, fullPath, path: fullPath, query, params: {}, hash: '', meta, matched: [{ meta } as RouteRecordNormalized], redirectedFrom: undefined }
}

const signedOut = { isAuthenticated: false, hasRole: () => false }
const as = (role: Role) => ({ isAuthenticated: true, hasRole: (roles: readonly Role[]) => roles.includes(role) })

describe('resolveNavigation', () => {
  it('sends a signed-out visitor to the sign-in page, remembering the target', () => {
    expect(resolveNavigation(route('documents', '/documentos'), signedOut)).toEqual({
      name: 'login',
      query: { redirect: '/documentos' },
    })
  })

  it('marks the redirect when the session expired', () => {
    expect(resolveNavigation(route('ask', '/preguntar'), { ...signedOut, expired: true })).toEqual({
      name: 'login',
      query: { motivo: 'vencida' },
    })
  })

  it('lets anyone open the sign-in page and sends a signed-in user home', () => {
    expect(resolveNavigation(route('login', '/ingresar', { public: true }), signedOut)).toBe(true)
    expect(resolveNavigation(route('login', '/ingresar', { public: true }), as('staff'))).toEqual({ name: 'ask' })
    expect(
      resolveNavigation(route('login', '/ingresar', { public: true }, { redirect: '/documentos/3' }), as('staff')),
    ).toBe('/documentos/3')
  })

  it('keeps Costo y calidad for owner', () => {
    const usage = route('usage', '/costo', { roles: ['owner'] })
    expect(resolveNavigation(usage, as('owner'))).toBe(true)
    expect(resolveNavigation(usage, as('staff'))).toEqual({ name: 'ask' })
  })
})

describe('safeRedirect', () => {
  it('accepts only in-app paths', () => {
    expect(safeRedirect('/documentos?q=x')).toBe('/documentos?q=x')
    expect(safeRedirect('https://example.com')).toBeNull()
    expect(safeRedirect('//example.com')).toBeNull()
    expect(safeRedirect('/ingresar')).toBeNull()
    expect(safeRedirect(['/a'])).toBeNull()
  })
})
