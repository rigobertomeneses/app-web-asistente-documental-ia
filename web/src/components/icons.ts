// Stroke icons drawn for the sketches (docs/design/folio-*.html), 24×24, stroke = currentColor.
type Shape =
  | { tag: 'path'; attrs: { d: string } }
  | { tag: 'circle'; attrs: { cx: number; cy: number; r: number } }
  | { tag: 'rect'; attrs: { x: number; y: number; width: number; height: number; rx: number } }

const p = (d: string): Shape => ({ tag: 'path', attrs: { d } })
const c = (cx: number, cy: number, r: number): Shape => ({ tag: 'circle', attrs: { cx, cy, r } })
const r = (x: number, y: number, width: number, height: number, rx: number): Shape => ({
  tag: 'rect',
  attrs: { x, y, width, height, rx },
})

export const icons = {
  chat: [p('M21 12a8 8 0 0 1-11.6 7.1L4 20l1-4.6A8 8 0 1 1 21 12z')],
  document: [p('M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z'), p('M14 3v5h5M9 13h6M9 17h4')],
  chart: [p('M4 20V10M10 20V4M16 20v-7M22 20H2')],
  search: [c(11, 11, 7), p('M20 20l-3.5-3.5')],
  sun: [
    c(12, 12, 4),
    p('M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4'),
  ],
  moon: [p('M20 14.5A8 8 0 1 1 9.5 4a6.5 6.5 0 0 0 10.5 10.5z')],
  mail: [r(3, 5, 18, 14, 2), p('M3 7l9 6 9-6')],
  lock: [r(5, 11, 14, 10, 2), p('M8 11V8a4 4 0 0 1 8 0v3')],
  arrowRight: [p('M5 12h13M13 6l6 6-6 6')],
  arrowUp: [p('M12 19V5M6 11l6-6 6 6')],
  plus: [p('M12 5v14M5 12h14')],
  close: [p('M6 6l12 12M18 6L6 18')],
  check: [p('M5 12.5l4.5 4.5L19 7.5')],
  chevronRight: [p('M9 6l6 6-6 6')],
  chevronDown: [p('M6 9l6 6 6-6')],
  clock: [c(12, 12, 9), p('M12 7v5l3 2')],
  money: [
    c(12, 12, 9),
    p('M15 9.5c-.5-1-1.6-1.5-3-1.5-1.7 0-3 .8-3 2s1.3 1.7 3 2 3 .8 3 2-1.3 2-3 2c-1.4 0-2.5-.5-3-1.5M12 6v2M12 16v2'),
  ],
  sparkle: [p('M12 3l1.8 5.2L19 10l-5.2 1.8L12 17l-1.8-5.2L5 10l5.2-1.8z')],
  shield: [p('M12 3l8 3v6c0 4.5-3.4 8.3-8 9-4.6-.7-8-4.5-8-9V6z'), p('M9 12l2 2 4-4')],
  warning: [p('M12 9v4M12 17h.01M10.3 3.9L2 18a2 2 0 0 0 1.7 3h16.6a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z')],
  refresh: [p('M20 11a8 8 0 0 0-14.3-4.9L4 8M4 4v4h4M4 13a8 8 0 0 0 14.3 4.9L20 16M20 20v-4h-4')],
  trash: [p('M4 7h16M10 11v6M14 11v6M6 7l1 13h10l1-13M9 7V4h6v3')],
  external: [p('M14 4h6v6M20 4l-9 9M19 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1h5')],
  copy: [r(8, 8, 12, 12, 2), p('M16 8V5a1 1 0 0 0-1-1H5a1 1 0 0 0-1 1v10a1 1 0 0 0 1 1h3')],
  stop: [r(7, 7, 10, 10, 1.5)],
  thumbUp: [p('M7 11v9H4v-9zM7 11l4-8a2 2 0 0 1 2 2v4h5a2 2 0 0 1 2 2.3l-1.2 7A2 2 0 0 1 16.8 20H7')],
  logout: [p('M15 4h3a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-3M10 17l-5-5 5-5M5 12h11')],
  eye: [p('M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z'), c(12, 12, 3)],
  eyeOff: [p('M3 3l18 18M10.6 5.1A10.6 10.6 0 0 1 12 5c6.4 0 10 7 10 7a17 17 0 0 1-3.2 4M6.6 6.6A17 17 0 0 0 2 12s3.6 7 10 7a9.7 9.7 0 0 0 5.4-1.6M9.9 9.9a3 3 0 0 0 4.2 4.2')],
  inbox: [p('M3 13h5l1.5 3h5L16 13h5'), p('M5 5h14l2 8v5a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1v-5z')],
} satisfies Record<string, Shape[]>

export type IconName = keyof typeof icons
