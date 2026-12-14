import type { ApiErrorBody, ApiErrorCode } from './types'

/** Every failed request ends here: HTTP errors, network failures and aborted requests. */
export class ApiError extends Error {
  readonly status: number
  readonly code: ApiErrorCode | (string & {})
  readonly errors: Record<string, string[]>

  constructor(status: number, code: string, message: string, errors: Record<string, string[]> = {}) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.errors = errors
  }

  /** First message for a field of a 422 answer, if any. */
  fieldError(field: string): string | undefined {
    return this.errors[field]?.[0]
  }
}

export function isApiError(value: unknown): value is ApiError {
  return value instanceof ApiError
}

const codeByStatus: Record<number, ApiErrorCode> = {
  400: 'bad_request',
  401: 'unauthenticated',
  403: 'forbidden',
  404: 'not_found',
  409: 'document_processing',
  413: 'file_too_large',
  415: 'unsupported_file_type',
  422: 'validation_failed',
  429: 'rate_limited',
  502: 'model_unavailable',
}

function isErrorBody(value: unknown): value is ApiErrorBody {
  if (typeof value !== 'object' || value === null) return false
  const body = value as Record<string, unknown>
  return typeof body.code === 'string' && typeof body.message === 'string'
}

function normalizeFieldErrors(value: unknown): Record<string, string[]> {
  if (typeof value !== 'object' || value === null) return {}
  const result: Record<string, string[]> = {}
  for (const [field, messages] of Object.entries(value as Record<string, unknown>)) {
    // Field names come as the API serializes them; the panel reads them in camelCase.
    const key = field.length > 0 ? field[0].toLowerCase() + field.slice(1) : field
    if (Array.isArray(messages)) result[key] = messages.map(String)
    else if (typeof messages === 'string') result[key] = [messages]
  }
  return result
}

/** Builds an ApiError from a non-2xx response, whatever its body looks like. */
export async function errorFromResponse(response: Response): Promise<ApiError> {
  let body: unknown = null
  try {
    const text = await response.text()
    body = text ? JSON.parse(text) : null
  } catch {
    body = null
  }
  if (isErrorBody(body)) {
    return new ApiError(response.status, body.code, body.message, normalizeFieldErrors(body.errors))
  }
  const code = codeByStatus[response.status] ?? 'internal_error'
  return new ApiError(response.status, code, response.statusText || code)
}

/** Builds an ApiError from something fetch threw (network down, CORS, abort). */
export function errorFromThrown(thrown: unknown): ApiError {
  if (thrown instanceof ApiError) return thrown
  if (thrown instanceof DOMException && thrown.name === 'AbortError') {
    return new ApiError(0, 'aborted', 'The request was cancelled.')
  }
  const message = thrown instanceof Error ? thrown.message : String(thrown)
  return new ApiError(0, 'network_error', message)
}

/** Shape a stream `error` event into the same ApiError the rest of the panel handles. */
export function errorFromBody(status: number, body: ApiErrorBody): ApiError {
  return new ApiError(status, body.code, body.message, normalizeFieldErrors(body.errors))
}
