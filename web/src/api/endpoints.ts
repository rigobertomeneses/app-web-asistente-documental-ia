// One function per endpoint of docs/api.md. Feature folders may add their own helpers on top of
// `http`; these are the shared ones.
import { http, postStream } from './http'
import type {
  AskStreamEvent,
  Chunk,
  Conversation,
  CreateConversationRequest,
  DocumentDetail,
  DocumentQuery,
  DocumentSummary,
  EvaluationRun,
  Health,
  LoginRequest,
  LoginResponse,
  Page,
  PageQuery,
  UsageQuery,
  UsageRecord,
  UsageSummary,
  User,
} from './types'

export const authApi = {
  login: (body: LoginRequest) => http.post<LoginResponse>('/auth/login', body),
  me: (signal?: AbortSignal) => http.get<User>('/me', { signal }),
}

export const healthApi = {
  get: () => http.get<Health>('/health'),
}

export const documentsApi = {
  list: (query: DocumentQuery = {}, signal?: AbortSignal) =>
    http.get<Page<DocumentSummary>>('/documents', { query, signal }),
  get: (id: number, signal?: AbortSignal) => http.get<DocumentDetail>(`/documents/${id}`, { signal }),
  chunks: (id: number, query: PageQuery = {}, signal?: AbortSignal) =>
    http.get<Page<Chunk>>(`/documents/${id}/chunks`, { query, signal }),
  chunk: (chunkId: number, signal?: AbortSignal) => http.get<Chunk>(`/chunks/${chunkId}`, { signal }),
  upload: (file: File, title?: string) => {
    const form = new FormData()
    form.append('file', file)
    if (title) form.append('title', title)
    return http.post<DocumentSummary>('/documents', form)
  },
  remove: (id: number) => http.delete(`/documents/${id}`),
}

export const conversationsApi = {
  create: (body: CreateConversationRequest = {}) => http.post<Conversation>('/conversations', body),
  list: (query: PageQuery = {}, signal?: AbortSignal) =>
    http.get<Page<Conversation>>('/conversations', { query, signal }),
  get: (id: number, signal?: AbortSignal) => http.get<Conversation>(`/conversations/${id}`, { signal }),
  remove: (id: number) => http.delete(`/conversations/${id}`),
  /** Answer stream. Iterate with `for await`; abort the signal to cancel (stopReason `cancelled`). */
  ask: (id: number, question: string, signal?: AbortSignal) =>
    postStream(`/conversations/${id}/ask`, { question }, { signal }) as AsyncGenerator<AskStreamEvent>,
}

export const usageApi = {
  summary: (query: Pick<UsageQuery, 'from' | 'to'> = {}, signal?: AbortSignal) =>
    http.get<UsageSummary>('/usage/summary', { query, signal }),
  requests: (query: UsageQuery = {}, signal?: AbortSignal) =>
    http.get<Page<UsageRecord>>('/usage/requests', { query, signal }),
}

export const evaluationApi = {
  runs: (signal?: AbortSignal) => http.get<EvaluationRun[]>('/evaluation/runs', { signal }),
  run: (id: number, signal?: AbortSignal) => http.get<EvaluationRun>(`/evaluation/runs/${id}`, { signal }),
}
