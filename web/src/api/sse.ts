// Server-sent events read from fetch + ReadableStream. EventSource cannot send a POST body or an
// Authorization header, which the answer stream needs (docs/api.md, «Answer stream»).

export interface SseMessage {
  event: string
  data: string
  id?: string
}

/**
 * Incremental parser for the text/event-stream format. Feed it text as it arrives (chunks can cut
 * a line or an event anywhere); it returns the events completed so far.
 */
export class SseParser {
  private buffer = ''
  private event = ''
  private data: string[] = []
  private id: string | undefined
  /** The previous chunk ended in \r: a \n at the start of the next one belongs to that line break. */
  private pendingCr = false

  push(text: string): SseMessage[] {
    if (this.pendingCr && text.startsWith('\n')) text = text.slice(1)
    this.pendingCr = false
    this.buffer += text
    const out: SseMessage[] = []
    // A \r ends the line at once (so the event is not delayed); if it was half of a \r\n split across chunks,
    // the \n is dropped when it arrives.
    for (;;) {
      const match = /\r\n|\r|\n/.exec(this.buffer)
      if (!match) break
      if (match[0] === '\r' && match.index === this.buffer.length - 1) this.pendingCr = true
      const line = this.buffer.slice(0, match.index)
      this.buffer = this.buffer.slice(match.index + match[0].length)
      const message = this.line(line)
      if (message) out.push(message)
    }
    return out
  }

  /** Call when the stream ends: dispatches an event that was not followed by a blank line. */
  flush(): SseMessage[] {
    const out: SseMessage[] = []
    if (this.buffer.length > 0) {
      const message = this.line(this.buffer)
      this.buffer = ''
      if (message) out.push(message)
    }
    const last = this.dispatch()
    if (last) out.push(last)
    return out
  }

  private line(line: string): SseMessage | null {
    if (line === '') return this.dispatch()
    if (line.startsWith(':')) return null // comment / keep-alive
    const colon = line.indexOf(':')
    const field = colon === -1 ? line : line.slice(0, colon)
    let value = colon === -1 ? '' : line.slice(colon + 1)
    if (value.startsWith(' ')) value = value.slice(1)
    switch (field) {
      case 'event':
        this.event = value
        break
      case 'data':
        this.data.push(value)
        break
      case 'id':
        this.id = value
        break
      default:
        break // `retry` and unknown fields are ignored
    }
    return null
  }

  private dispatch(): SseMessage | null {
    if (this.data.length === 0) {
      this.event = ''
      return null
    }
    const message: SseMessage = { event: this.event || 'message', data: this.data.join('\n') }
    if (this.id !== undefined) message.id = this.id
    this.event = ''
    this.data = []
    return message
  }
}

/** Reads a response body as SSE, yielding each event as soon as it is complete. */
export async function* readSse(body: ReadableStream<Uint8Array>, signal?: AbortSignal): AsyncGenerator<SseMessage> {
  const reader = body.getReader()
  const decoder = new TextDecoder()
  const parser = new SseParser()
  const onAbort = () => {
    reader.cancel().catch(() => undefined)
  }
  signal?.addEventListener('abort', onAbort, { once: true })
  try {
    for (;;) {
      if (signal?.aborted) return
      const { done, value } = await reader.read()
      if (done) break
      yield* parser.push(decoder.decode(value, { stream: true }))
    }
    if (signal?.aborted) return
    yield* parser.push(decoder.decode())
    yield* parser.flush()
  } finally {
    signal?.removeEventListener('abort', onAbort)
    reader.releaseLock()
  }
}
