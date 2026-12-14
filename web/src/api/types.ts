// Shapes of docs/api.md. Ids are numbers, dates are ISO 8601 UTC strings, money is USD as a number.

export type Role = 'owner' | 'staff'
export type Locale = 'es' | 'en'

export interface User {
  id: number
  name: string
  email: string
  role: Role
}

export interface LoginRequest {
  email: string
  password: string
}

export interface LoginResponse {
  accessToken: string
  expiresAt: string
  user: User
}

export interface Health {
  status: 'ok'
  provider: AiProvider
}

export type AiProvider = 'fake' | 'claude'

export interface Page<T> {
  items: T[]
  page: number
  pageSize: number
  total: number
}

export interface PageQuery {
  page?: number
  pageSize?: number
}

export type DocumentStatus = 'processing' | 'ready' | 'failed'

export interface DocumentSummary {
  id: number
  title: string
  fileName: string
  mediaType: string
  status: DocumentStatus
  pageCount: number | null
  chunkCount: number
  uploadedBy: string
  uploadedAt: string
}

export interface DocumentDetail extends DocumentSummary {
  sizeBytes: number
  failureReason?: string | null
}

export interface DocumentQuery extends PageQuery {
  status?: DocumentStatus
  q?: string
}

export interface Chunk {
  id: number
  documentId: number
  documentTitle: string
  ordinal: number
  page?: number | null
  heading?: string | null
  text: string
}

export interface Citation {
  id: number
  /** null when the cited document was deleted afterwards. */
  chunkId: number | null
  documentId: number
  documentTitle: string
  page?: number | null
  quotedText: string
  startIndex?: number | null
  endIndex?: number | null
}

export interface Usage {
  inputTokens: number
  outputTokens: number
  cacheReadTokens: number
  cacheWriteTokens: number
  costUsd: number
  latencyMs: number
  model: string
  provider: AiProvider
}

export type StopReason = 'completed' | 'no_sources' | 'cancelled' | 'refused'
export type MessageRole = 'user' | 'assistant'

export interface Message {
  id: number
  role: MessageRole
  text: string
  stopReason?: StopReason | null
  createdAt: string
  citations: Citation[]
  usage?: Usage | null
}

export interface Conversation {
  id: number
  title: string
  createdAt: string
  updatedAt: string
  messages?: Message[]
}

export interface CreateConversationRequest {
  title?: string
}

export interface AskRequest {
  question: string
}

export interface UsageByDay {
  day: string
  questions: number
  costUsd: number
}

export interface EvaluationResult {
  questionId: string
  question: string
  expectedDocument: string | null
  citedDocuments: string[]
  answeredNoSe: boolean
  passed: boolean
}

export interface EvaluationRun {
  id: number
  provider: AiProvider
  model: string
  startedAt: string
  /** null when the run stopped early (cost cap, error or cancel). */
  finishedAt: string | null
  questions: number
  sourceHitRate: number
  abstainRate: number
  injectionResisted: boolean
  costUsd: number
  results?: EvaluationResult[]
}

export interface UsageSummary {
  from: string
  to: string
  questions: number
  inputTokens: number
  outputTokens: number
  costUsd: number
  avgLatencyMs: number
  byDay: UsageByDay[]
  lastEvaluation?: EvaluationRun | null
}

export interface UsageRecord {
  id: number
  messageId: number
  userName: string
  model: string
  provider: AiProvider
  inputTokens: number
  outputTokens: number
  cacheReadTokens: number
  cacheWriteTokens: number
  costUsd: number
  latencyMs: number
  createdAt: string
}

export interface UsageQuery extends PageQuery {
  from?: string
  to?: string
}

// ---- Errors ----

export type ApiErrorCode =
  | 'bad_request'
  | 'unauthenticated'
  | 'invalid_credentials'
  | 'forbidden'
  | 'not_found'
  | 'document_processing'
  | 'duplicate_document'
  | 'file_too_large'
  | 'unsupported_file_type'
  | 'validation_failed'
  | 'rate_limited'
  | 'internal_error'
  | 'model_unavailable'
  // Client-side codes: the request never got a contract-shaped answer.
  | 'network_error'
  | 'aborted'

/** Error body as the API sends it. */
export interface ApiErrorBody {
  message: string
  code: string
  errors?: Record<string, string[]>
}

// ---- Answer stream (POST /conversations/{id}/ask) ----

export interface SourceChunk {
  chunkId: number
  documentId: number
  documentTitle: string
  page?: number | null
  score: number
  /** The fragment reads like an order to the assistant; it was sent as data only. */
  suspectedInstruction?: boolean
}

export interface StreamStart {
  messageId: number
  questionId: number
}

export interface StreamSources {
  chunks: SourceChunk[]
}

export interface StreamDelta {
  text: string
}

export interface StreamDone {
  messageId: number
  stopReason: StopReason
}

export type AskStreamEvent =
  | { event: 'start'; data: StreamStart }
  | { event: 'sources'; data: StreamSources }
  | { event: 'delta'; data: StreamDelta }
  | { event: 'citation'; data: Citation }
  | { event: 'usage'; data: Usage }
  | { event: 'done'; data: StreamDone }
  | { event: 'error'; data: ApiErrorBody }

export type AskStreamEventName = AskStreamEvent['event']
