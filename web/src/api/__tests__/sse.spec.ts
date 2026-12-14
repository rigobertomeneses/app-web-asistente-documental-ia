import { describe, expect, it } from 'vitest'
import { readSse, SseParser, type SseMessage } from '../sse'

function streamOf(...chunks: string[]): ReadableStream<Uint8Array> {
  const encoder = new TextEncoder()
  return new ReadableStream({
    start(controller) {
      for (const chunk of chunks) controller.enqueue(encoder.encode(chunk))
      controller.close()
    },
  })
}

async function collect(stream: ReadableStream<Uint8Array>, signal?: AbortSignal): Promise<SseMessage[]> {
  const out: SseMessage[] = []
  for await (const message of readSse(stream, signal)) out.push(message)
  return out
}

describe('SseParser', () => {
  it('parses named events separated by a blank line', () => {
    const parser = new SseParser()
    const events = parser.push('event: start\ndata: {"messageId":2,"questionId":1}\n\nevent: delta\ndata: {"text":"Hola"}\n\n')
    expect(events).toEqual([
      { event: 'start', data: '{"messageId":2,"questionId":1}' },
      { event: 'delta', data: '{"text":"Hola"}' },
    ])
  })

  it('keeps partial input until the event is complete, even when a chunk cuts a line', () => {
    const parser = new SseParser()
    expect(parser.push('event: del')).toEqual([])
    expect(parser.push('ta\ndata: {"te')).toEqual([])
    expect(parser.push('xt":"a"}\n')).toEqual([])
    expect(parser.push('\n')).toEqual([{ event: 'delta', data: '{"text":"a"}' }])
  })

  it('accepts CRLF and CR line endings, including a CRLF split across chunks', () => {
    const parser = new SseParser()
    expect(parser.push('event: done\r\ndata: x\r')).toEqual([])
    expect(parser.push('\n\r\n')).toEqual([{ event: 'done', data: 'x' }])
    expect(parser.push('data: y\r\r')).toEqual([{ event: 'message', data: 'y' }])
  })

  it('joins multiple data lines with a newline and defaults the event name to message', () => {
    const parser = new SseParser()
    expect(parser.push('data: one\ndata: two\n\n')).toEqual([{ event: 'message', data: 'one\ntwo' }])
  })

  it('ignores comments, unknown fields and events without data', () => {
    const parser = new SseParser()
    expect(parser.push(': keep-alive\nretry: 1000\nfoo: bar\n\nevent: ping\n\n')).toEqual([])
  })

  it('removes only one leading space from a value and keeps the id', () => {
    const parser = new SseParser()
    expect(parser.push('id: 7\ndata:  two spaces\n\n')).toEqual([{ event: 'message', data: ' two spaces', id: '7' }])
  })

  it('does not leak the event name of one event into the next', () => {
    const parser = new SseParser()
    const events = parser.push('event: citation\ndata: 1\n\ndata: 2\n\n')
    expect(events.map((e) => e.event)).toEqual(['citation', 'message'])
  })

  it('flush dispatches a last event that had no trailing blank line', () => {
    const parser = new SseParser()
    expect(parser.push('event: done\ndata: {"stopReason":"completed"}')).toEqual([])
    expect(parser.flush()).toEqual([{ event: 'done', data: '{"stopReason":"completed"}' }])
  })
})

describe('readSse', () => {
  it('yields events across arbitrary chunk boundaries and multi-byte characters', async () => {
    const text = 'event: delta\ndata: {"text":"pasá ñandú"}\n\nevent: done\ndata: {}\n\n'
    const bytes = new TextEncoder().encode(text)
    // Cut in the middle of «á» (2 bytes in UTF-8).
    const cut = new TextEncoder().encode('event: delta\ndata: {"text":"pas').length + 1
    const stream = new ReadableStream<Uint8Array>({
      start(controller) {
        controller.enqueue(bytes.slice(0, cut))
        controller.enqueue(bytes.slice(cut))
        controller.close()
      },
    })
    expect(await collect(stream)).toEqual([
      { event: 'delta', data: '{"text":"pasá ñandú"}' },
      { event: 'done', data: '{}' },
    ])
  })

  it('stops reading when the signal is aborted', async () => {
    const controller = new AbortController()
    controller.abort()
    expect(await collect(streamOf('data: 1\n\n', 'data: 2\n\n'), controller.signal)).toEqual([])
  })
})
