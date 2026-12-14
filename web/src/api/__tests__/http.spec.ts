import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../errors'
import { configureHttp, http, postStream } from '../http'
import { conversationsApi, documentsApi } from '../endpoints'

const BASE = 'http://api.test/api/v1'

function json(status: number, body: unknown, headers: Record<string, string> = {}): Response {
  return new Response(body === undefined ? null : JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json', ...headers },
  })
}

function sse(text: string): Response {
  return new Response(new TextEncoder().encode(text), { status: 200, headers: { 'Content-Type': 'text/event-stream' } })
}

let fetchMock: ReturnType<typeof vi.fn<typeof fetch>>
let token: string | null
let onUnauthorized: ReturnType<typeof vi.fn<(error: ApiError) => void>>

function lastCall(): { url: string; init: RequestInit; headers: Record<string, string> } {
  const [url, init] = fetchMock.mock.calls.at(-1) as [string, RequestInit]
  return { url, init, headers: init.headers as Record<string, string> }
}

beforeEach(() => {
  fetchMock = vi.fn<typeof fetch>()
  token = null
  onUnauthorized = vi.fn<(error: ApiError) => void>()
  configureHttp({
    baseUrl: `${BASE}/`,
    fetch: fetchMock,
    getToken: () => token,
    getLocale: () => 'en',
    onUnauthorized,
  })
})

afterEach(() => {
  vi.restoreAllMocks()
})

describe('http client', () => {
  it('joins the base URL and path, drops empty query values and sends the language', async () => {
    fetchMock.mockResolvedValue(json(200, { items: [], page: 1, pageSize: 20, total: 0 }))
    await documentsApi.list({ q: 'honorarios', status: undefined, page: 2 })
    const { url, headers, init } = lastCall()
    expect(url).toBe(`${BASE}/documents?q=honorarios&page=2`)
    expect(init.method).toBe('GET')
    expect(headers['Accept-Language']).toBe('en')
    expect(headers.Authorization).toBeUndefined()
  })

  it('sends the bearer token and a JSON body', async () => {
    token = 'abc.def.ghi'
    fetchMock.mockResolvedValue(json(201, { id: 1, title: 'x', createdAt: '', updatedAt: '' }))
    const created = await conversationsApi.create({ title: 'x' })
    const { headers, init } = lastCall()
    expect(created.id).toBe(1)
    expect(headers.Authorization).toBe('Bearer abc.def.ghi')
    expect(headers['Content-Type']).toBe('application/json')
    expect(init.body).toBe('{"title":"x"}')
  })

  it('lets the browser set the multipart boundary for uploads', async () => {
    fetchMock.mockResolvedValue(json(202, { id: 3, status: 'processing' }))
    await documentsApi.upload(new File(['# Hola'], 'hola.md', { type: 'text/markdown' }), 'Hola')
    const { headers, init } = lastCall()
    expect(init.body).toBeInstanceOf(FormData)
    expect(headers['Content-Type']).toBeUndefined()
  })

  it('resolves undefined for 204', async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 204 }))
    await expect(documentsApi.remove(4)).resolves.toBeUndefined()
  })

  it('normalizes a contract error with field errors (camelCase keys)', async () => {
    fetchMock.mockResolvedValue(
      json(422, { message: 'Invalid', code: 'validation_failed', errors: { Email: ['Required'], password: 'Too short' } }),
    )
    const error = await http.post('/auth/login', { email: '', password: '' }).catch((e: unknown) => e)
    expect(error).toBeInstanceOf(ApiError)
    expect(error).toMatchObject({ status: 422, code: 'validation_failed', message: 'Invalid' })
    expect((error as ApiError).errors).toEqual({ email: ['Required'], password: ['Too short'] })
    expect((error as ApiError).fieldError('email')).toBe('Required')
  })

  it('maps a body that is not the contract shape to a code from the status', async () => {
    fetchMock.mockResolvedValue(new Response('<html>Bad gateway</html>', { status: 502, statusText: 'Bad Gateway' }))
    await expect(http.get('/health')).rejects.toMatchObject({ status: 502, code: 'model_unavailable' })
    fetchMock.mockResolvedValue(new Response('', { status: 503 }))
    await expect(http.get('/health')).rejects.toMatchObject({ status: 503, code: 'internal_error' })
  })

  it('turns a network failure into network_error and an abort into aborted', async () => {
    fetchMock.mockRejectedValueOnce(new TypeError('Failed to fetch'))
    await expect(http.get('/health')).rejects.toMatchObject({ status: 0, code: 'network_error' })
    fetchMock.mockRejectedValueOnce(new DOMException('aborted', 'AbortError'))
    await expect(http.get('/health')).rejects.toMatchObject({ status: 0, code: 'aborted' })
  })

  it('calls onUnauthorized on a 401 when the request carried a token', async () => {
    token = 'expired'
    fetchMock.mockResolvedValue(json(401, { message: 'Expired', code: 'unauthenticated' }))
    await expect(http.get('/me')).rejects.toMatchObject({ code: 'unauthenticated' })
    expect(onUnauthorized).toHaveBeenCalledTimes(1)
  })

  it('does not end the session on a 401 without a token (wrong password on the sign-in form)', async () => {
    fetchMock.mockResolvedValue(json(401, { message: 'No', code: 'invalid_credentials' }))
    await expect(http.post('/auth/login', { email: 'a@example.com', password: 'x' })).rejects.toMatchObject({
      code: 'invalid_credentials',
    })
    expect(onUnauthorized).not.toHaveBeenCalled()
  })
})

describe('postStream', () => {
  it('posts with the token and yields typed events with JSON data', async () => {
    token = 't'
    fetchMock.mockResolvedValue(
      sse(
        'event: start\ndata: {"messageId":10,"questionId":9}\n\n' +
          'event: delta\ndata: {"text":"Cuesta "}\n\n' +
          'event: done\ndata: {"messageId":10,"stopReason":"completed"}\n\n',
      ),
    )
    const events = []
    for await (const event of conversationsApi.ask(5, '¿Cuánto cuesta?')) events.push(event)
    const { url, init, headers } = lastCall()
    expect(url).toBe(`${BASE}/conversations/5/ask`)
    expect(init.method).toBe('POST')
    expect(init.body).toBe('{"question":"¿Cuánto cuesta?"}')
    expect(headers.Accept).toBe('text/event-stream')
    expect(headers.Authorization).toBe('Bearer t')
    expect(events).toEqual([
      { event: 'start', data: { messageId: 10, questionId: 9 } },
      { event: 'delta', data: { text: 'Cuesta ' } },
      { event: 'done', data: { messageId: 10, stopReason: 'completed' } },
    ])
  })

  it('yields an error event and then throws it as ApiError', async () => {
    fetchMock.mockResolvedValue(sse('event: error\ndata: {"message":"Down","code":"model_unavailable"}\n\n'))
    const seen: string[] = []
    const run = async () => {
      for await (const event of postStream('/conversations/1/ask', { question: 'x' })) seen.push(event.event)
    }
    await expect(run()).rejects.toMatchObject({ code: 'model_unavailable' })
    expect(seen).toEqual(['error'])
  })

  it('rejects with the contract error when the stream cannot start', async () => {
    fetchMock.mockResolvedValue(json(409, { message: 'Processing', code: 'document_processing' }))
    const run = async () => {
      for await (const event of postStream('/conversations/1/ask', { question: 'x' })) void event
    }
    await expect(run()).rejects.toMatchObject({ status: 409, code: 'document_processing' })
  })
})
