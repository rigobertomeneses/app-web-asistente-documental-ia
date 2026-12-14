import { ApiError, errorFromBody, errorFromResponse, errorFromThrown } from './errors'
import { readSse } from './sse'
import type { ApiErrorBody, Locale } from './types'

export const DEFAULT_API_URL = 'http://localhost:5100/api/v1'

/**
 * What the client needs from the rest of the app. The auth store and i18n plug themselves in at
 * start-up (app/setup.ts), so this module does not import Pinia, the router or vue-i18n.
 */
export interface HttpContext {
  baseUrl: string
  getToken: () => string | null
  getLocale: () => Locale
  /** Called once per request that carried a token and got 401: the session is over. */
  onUnauthorized: (error: ApiError) => void
  fetch: typeof fetch
}

export type QueryValue = string | number | boolean | null | undefined
export type Query = Record<string, QueryValue>

export interface RequestOptions {
  query?: object
  body?: unknown
  headers?: Record<string, string>
  signal?: AbortSignal
}

function resolveBaseUrl(): string {
  const fromEnv = import.meta.env?.VITE_API_URL as string | undefined
  return (fromEnv && fromEnv.trim()) || DEFAULT_API_URL
}

const context: HttpContext = {
  baseUrl: resolveBaseUrl(),
  getToken: () => null,
  getLocale: () => 'es',
  onUnauthorized: () => undefined,
  fetch: (...args) => globalThis.fetch(...args),
}

export function configureHttp(partial: Partial<HttpContext>): void {
  Object.assign(context, partial)
}

export function getHttpContext(): Readonly<HttpContext> {
  return context
}

export function buildUrl(path: string, query?: object): string {
  const base = context.baseUrl.replace(/\/+$/, '')
  const url = `${base}/${path.replace(/^\/+/, '')}`
  if (!query) return url
  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(query as Query)) {
    if (value === undefined || value === null || value === '') continue
    params.append(key, String(value))
  }
  const qs = params.toString()
  return qs ? `${url}?${qs}` : url
}

function buildInit(method: string, options: RequestOptions, accept: string): { init: RequestInit; authed: boolean } {
  const headers: Record<string, string> = {
    Accept: accept,
    'Accept-Language': context.getLocale(),
    ...options.headers,
  }
  const token = context.getToken()
  if (token) headers.Authorization = `Bearer ${token}`

  let body: BodyInit | undefined
  if (options.body instanceof FormData) {
    body = options.body // the browser sets the multipart boundary
  } else if (options.body !== undefined) {
    headers['Content-Type'] = 'application/json'
    body = JSON.stringify(options.body)
  }
  return { init: { method, headers, body, signal: options.signal }, authed: Boolean(token) }
}

async function send(method: string, path: string, options: RequestOptions, accept: string): Promise<Response> {
  const { init, authed } = buildInit(method, options, accept)
  let response: Response
  try {
    response = await context.fetch(buildUrl(path, options.query), init)
  } catch (thrown) {
    throw errorFromThrown(thrown)
  }
  if (!response.ok) {
    const error = await errorFromResponse(response)
    // A 401 on a request that carried a token means the session expired or was revoked.
    // A 401 without a token (the login form) is just an answer for that form.
    if (response.status === 401 && authed) context.onUnauthorized(error)
    throw error
  }
  return response
}

/** JSON request. Resolves with the parsed body, or undefined for 204. Rejects with ApiError. */
export async function request<T>(method: string, path: string, options: RequestOptions = {}): Promise<T> {
  const response = await send(method, path, options, 'application/json')
  if (response.status === 204) return undefined as T
  const text = await response.text()
  if (!text) return undefined as T
  try {
    return JSON.parse(text) as T
  } catch {
    throw new ApiError(response.status, 'internal_error', 'The server answered with invalid JSON.')
  }
}

export const http = {
  get: <T>(path: string, options?: Omit<RequestOptions, 'body'>) => request<T>('GET', path, options),
  post: <T>(path: string, body?: unknown, options?: RequestOptions) => request<T>('POST', path, { ...options, body }),
  put: <T>(path: string, body?: unknown, options?: RequestOptions) => request<T>('PUT', path, { ...options, body }),
  delete: <T = void>(path: string, options?: Omit<RequestOptions, 'body'>) => request<T>('DELETE', path, options),
}

export interface StreamEvent {
  event: string
  data: unknown
}

/**
 * POST with a JSON body and read the answer as server-sent events. Each `data:` is parsed as JSON
 * (raw text if it is not JSON). Abort with `signal` to stop; an `error` event is turned into a
 * thrown ApiError after it is yielded, so callers can show it and stop.
 */
export async function* postStream(
  path: string,
  body: unknown,
  options: Omit<RequestOptions, 'body'> = {},
): AsyncGenerator<StreamEvent> {
  const response = await send('POST', path, { ...options, body }, 'text/event-stream')
  if (!response.body) throw new ApiError(response.status, 'internal_error', 'The stream has no body.')
  try {
    for await (const message of readSse(response.body, options.signal)) {
      let data: unknown = message.data
      try {
        data = JSON.parse(message.data)
      } catch {
        // not JSON: keep the text
      }
      yield { event: message.event, data }
      if (message.event === 'error' && typeof data === 'object' && data !== null) {
        throw errorFromBody(response.status, data as ApiErrorBody)
      }
    }
  } catch (thrown) {
    throw errorFromThrown(thrown)
  }
}
