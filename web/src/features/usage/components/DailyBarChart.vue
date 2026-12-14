<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import type { Locale } from '@/api/types'
import { formatLongDay, formatNumber, formatShortDay, formatUsd, labelIndexes, niceTicks, type DayPoint } from '../usage'

// Bars drawn with plain SVG (no chart library): one bar per day, 0 for days without use, a few
// gridlines, a tooltip on hover or with the arrow keys. The page offers the same data as a table.
const props = defineProps<{ days: DayPoint[]; metric: 'cost' | 'questions'; label: string }>()
const { t, locale } = useI18n()
const lang = computed(() => locale.value as Locale)

const HEIGHT = 300
const PAD = { top: 20, right: 8, bottom: 30, left: 52 }

const box = ref<HTMLElement | null>(null)
const width = ref(640)
let observer: ResizeObserver | undefined

onMounted(() => {
  if (!box.value) return
  width.value = box.value.clientWidth || width.value
  if (typeof ResizeObserver === 'undefined') return
  observer = new ResizeObserver(([entry]) => {
    width.value = Math.max(280, Math.round(entry.contentRect.width))
  })
  observer.observe(box.value)
})
onBeforeUnmount(() => observer?.disconnect())

const values = computed(() => props.days.map((d) => (props.metric === 'cost' ? d.costUsd : d.questions)))
const ticks = computed(() => niceTicks(Math.max(0, ...values.value)))
const top = computed(() => ticks.value[ticks.value.length - 1])
const plotW = computed(() => width.value - PAD.left - PAD.right)
const plotH = HEIGHT - PAD.top - PAD.bottom
const band = computed(() => plotW.value / Math.max(1, props.days.length))
const barW = computed(() => Math.max(2, Math.min(28, band.value * 0.72)))

function y(value: number): number {
  return PAD.top + plotH - (value / top.value) * plotH
}
function bandX(index: number): number {
  return PAD.left + index * band.value
}
function barX(index: number): number {
  return bandX(index) + (band.value - barW.value) / 2
}

function tickLabel(value: number): string {
  if (props.metric === 'questions') return formatNumber(value, lang.value)
  const digits = top.value < 0.1 ? 3 : top.value < 10 ? 2 : 0
  return formatNumber(value, lang.value, digits)
}

const xLabels = computed(() => labelIndexes(props.days.length).map((i) => ({ i, text: formatShortDay(props.days[i].day, lang.value) })))

// ---- Tooltip ----

const active = ref<number | null>(null)
const activeDay = computed(() => (active.value === null ? null : props.days[active.value]))
const tooltipStyle = computed(() => {
  if (active.value === null) return {}
  const center = bandX(active.value) + band.value / 2
  const left = Math.min(Math.max(center, 110), width.value - 110)
  return { left: `${left}px`, top: `${Math.max(0, y(values.value[active.value]) - 62)}px` }
})

function onKeydown(event: KeyboardEvent): void {
  const last = props.days.length - 1
  if (last < 0) return
  const moves: Record<string, number> = { ArrowRight: 1, ArrowLeft: -1 }
  if (event.key in moves) {
    event.preventDefault()
    const from = active.value ?? (moves[event.key] > 0 ? -1 : last + 1)
    active.value = Math.min(last, Math.max(0, from + moves[event.key]))
  } else if (event.key === 'Home' || event.key === 'End') {
    event.preventDefault()
    active.value = event.key === 'Home' ? 0 : last
  } else if (event.key === 'Escape') {
    active.value = null
  }
}
</script>

<template>
  <div ref="box" class="relative w-full select-none" @mouseleave="active = null">
    <svg
      :width="width"
      :height="HEIGHT"
      :viewBox="`0 0 ${width} ${HEIGHT}`"
      role="img"
      :aria-label="label"
      tabindex="0"
      class="block max-w-full rounded-lg"
      @keydown="onKeydown"
      @blur="active = null"
    >
      <g class="text-faint" font-size="12" fill="currentColor">
        <template v-for="tick in ticks" :key="tick">
          <line :x1="PAD.left" :x2="width - PAD.right" :y1="y(tick)" :y2="y(tick)" stroke="var(--border)" :stroke-dasharray="tick === 0 ? undefined : '3 4'" />
          <text :x="PAD.left - 10" :y="y(tick) + 4" text-anchor="end">{{ tickLabel(tick) }}</text>
        </template>
        <text v-for="label in xLabels" :key="label.i" :x="bandX(label.i) + band / 2" :y="HEIGHT - 8" text-anchor="middle">{{ label.text }}</text>
      </g>

      <line
        v-if="active !== null"
        :x1="bandX(active) + band / 2"
        :x2="bandX(active) + band / 2"
        :y1="PAD.top - 8"
        :y2="PAD.top + plotH"
        stroke="var(--muted)"
        stroke-dasharray="3 3"
      />

      <g>
        <rect
          v-for="(value, i) in values"
          :key="days[i].day"
          :x="barX(i)"
          :y="y(value)"
          :width="barW"
          :height="Math.max(0, PAD.top + plotH - y(value))"
          rx="2"
          :fill="active === null || active === i ? 'var(--primary)' : 'color-mix(in srgb, var(--primary) 55%, transparent)'"
        />
      </g>

      <!-- Full-height hit areas: thin or zero bars are still easy to point at. -->
      <rect
        v-for="(day, i) in days"
        :key="`hit-${day.day}`"
        :x="bandX(i)"
        :y="PAD.top"
        :width="band"
        :height="plotH"
        fill="transparent"
        aria-hidden="true"
        @mouseenter="active = i"
      />
    </svg>

    <div
      v-if="activeDay"
      class="pointer-events-none absolute z-10 -translate-x-1/2 rounded-lg border border-border bg-surface px-3.5 py-2 whitespace-nowrap shadow-card"
      :style="tooltipStyle"
      role="status"
    >
      <p class="text-[12.5px] text-muted">{{ formatLongDay(activeDay.day, lang) }}</p>
      <p class="text-[14px] font-semibold">
        {{
          t('usage.chart.tooltip', {
            cost: formatUsd(activeDay.costUsd, lang),
            questions: t('usage.chart.questions', activeDay.questions),
          })
        }}
      </p>
    </div>
  </div>
</template>
