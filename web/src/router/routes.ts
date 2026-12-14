import type { RouteRecordRaw } from 'vue-router'
import type { Role } from '../api/types'

declare module 'vue-router' {
  interface RouteMeta {
    /** Reachable without a session (only the sign-in page). */
    public?: boolean
    /** Roles allowed; any signed-in user when absent. */
    roles?: readonly Role[]
    /** i18n key of the page title (document.title). */
    title?: string
  }
}

export const LOGIN_ROUTE = 'login'
export const HOME_ROUTE = 'ask'

export const routes: RouteRecordRaw[] = [
  {
    path: '/ingresar',
    name: LOGIN_ROUTE,
    component: () => import('../features/auth/LoginPage.vue'),
    meta: { public: true, title: 'login.title' },
  },
  {
    path: '/',
    component: () => import('../app/AppShell.vue'),
    children: [
      { path: '', redirect: { name: HOME_ROUTE } },
      {
        path: 'preguntar',
        name: HOME_ROUTE,
        component: () => import('../features/chat/ChatPage.vue'),
        meta: { title: 'nav.ask' },
      },
      {
        path: 'preguntar/:id(\\d+)',
        name: 'conversation',
        component: () => import('../features/chat/ChatPage.vue'),
        props: (route) => ({ id: Number(route.params.id) }),
        meta: { title: 'nav.ask' },
      },
      {
        path: 'documentos',
        name: 'documents',
        component: () => import('../features/documents/DocumentsPage.vue'),
        meta: { title: 'nav.documents' },
      },
      {
        path: 'documentos/:id(\\d+)',
        name: 'document',
        component: () => import('../features/documents/DocumentDetailPage.vue'),
        props: (route) => ({ id: Number(route.params.id) }),
        meta: { title: 'nav.documents' },
      },
      {
        path: 'costo',
        name: 'usage',
        component: () => import('../features/usage/UsagePage.vue'),
        meta: { title: 'nav.usage', roles: ['owner'] },
      },
      {
        path: ':pathMatch(.*)*',
        name: 'not-found',
        component: () => import('../app/NotFoundPage.vue'),
        meta: { title: 'notFound.title' },
      },
    ],
  },
]
