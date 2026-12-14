<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import { evaluationApi, usageApi } from '@/api/endpoints'
import type { Locale, UsageRecord } from '@/api/types'
import { AppCard, AppChip, AppIcon, AppSkeleton, EmptyState, ErrorState, StatusBadge } from '@/components'
import type { IconName } from '@/components'
import DailyBarChart from './components/DailyBarChart.vue'
import './i18n'
import { isUnfinished, type EvaluationRunWithEnd, type UsageSummaryWithEnd } from './types'
import {
  fillDays,
  formatNumber,
  formatPercent,
  formatSeconds,
  formatShortDay,
  formatUsd,
  modelsUsed,
  parsePeriod,
  PERIODS,
  rangeForPeriod,
  resultKind,
  sortResults,
  toDayKey,
  totalsByUser,
  weekdaysIn,
  type Period,
  type ResultKind,
} from './usage'

const REQUEST_PAGE_SIZE = 100
const MAX_REQUEST_PAGES = 5 // the «by user» block reads up to 500 answers

const { t, locale } = useI18n()
const lang = computed(() => locale.value as Locale)
const route = useRoute()
const router = useRouter()

const period = computed<Period>(() => parsePeriod(route.query.dias))
const range = computed(() => rangeForPeriod(period.value))

function setPeriod(value: Period): void {
  router.replace({ query: { ...route.query, dias: value === 30 ? undefined : String(value) } })
}

// ---- Data ----

const summary = ref<UsageSummaryWithEnd | null>(null)
const records = ref<UsageRecord[]>([])
const recordsTotal = ref(0)
const evaluation = ref<EvaluationRunWithEnd | null>(null)
const evaluationError = ref<unknown>(null)
const unfinishedRuns = ref<EvaluationRunWithEnd[]>([])
const loading = ref(true)
const loadError = ref<unknown>(null)
let controller: AbortController | null = null

async function loadRecords(signal: AbortSignal): Promise<void> {
  const all: UsageRecord[] = []
  let total = 0
  for (let page = 1; page <= MAX_REQUEST_PAGES; page++) {
    const result = await usageApi.requests({ ...range.value, page, pageSize: REQUEST_PAGE_SIZE }, signal)
    all.push(...result.items)
    total = result.total
    if (all.length >= total || result.items.length === 0) break
  }
  records.value = all
  recordsTotal.value = total
}

async function loadEvaluation(last: EvaluationRunWithEnd | null | undefined, signal: AbortSignal): Promise<void> {
  evaluation.value = last ?? null
  evaluationError.value = null
  try {
    const runs = (await evaluationApi.runs(signal)) as EvaluationRunWithEnd[]
    // Runs cut short (cost cap, error, cancel) never count; they are only pointed out.
    unfinishedRuns.value = runs.filter((run) => isUnfinished(run) && (!last || run.startedAt > last.startedAt))
    if (last) evaluation.value = (await evaluationApi.run(last.id, signal)) as EvaluationRunWithEnd
  } catch (error) {
    if (!signal.aborted) evaluationError.value = error
  }
}

async function load(): Promise<void> {
  controller?.abort()
  const current = new AbortController()
  controller = current
  loading.value = true
  loadError.value = null
  try {
    const result = (await usageApi.summary(range.value, current.signal)) as UsageSummaryWithEnd
    await Promise.all([loadRecords(current.signal), loadEvaluation(result.lastEvaluation, current.signal)])
    if (current.signal.aborted) return
    summary.value = result
  } catch (error) {
    if (!current.signal.aborted) loadError.value = error
  } finally {
    if (!current.signal.aborted) loading.value = false
  }
}

watch(period, () => load(), { immediate: true })
onBeforeUnmount(() => controller?.abort())

// ---- KPIs ----

const days = computed(() => (summary.value ? fillDays(summary.value.byDay, range.value) : []))
const users = computed(() => totalsByUser(records.value))
const models = computed(() => modelsUsed(records.value))
const allFake = computed(() => records.value.length > 0 && records.value.every((r) => r.provider === 'fake'))

const subtitle = computed(() => {
  const parts = [t('usage.subtitle', { days: period.value })]
  if (models.value.length > 0) parts.push(t('usage.model', { model: models.value.join(', ') }))
  return parts.join(' · ')
})

interface Kpi {
  key: string
  icon: IconName
  label: string
  value: string
  hint: string
}

const kpis = computed<Kpi[]>(() => {
  const s = summary.value
  if (!s) return []
  const workdays = Math.max(1, weekdaysIn(range.value))
  const last = evaluation.value
  return [
    {
      key: 'questions',
      icon: 'chat',
      label: t('usage.kpi.questions'),
      value: formatNumber(s.questions, lang.value),
      hint: t('usage.kpi.questionsHint', { n: formatNumber(s.questions / workdays, lang.value, 1) }),
    },
    {
      key: 'cost',
      icon: 'money',
      label: t('usage.kpi.cost'),
      value: formatUsd(s.costUsd, lang.value, 2),
      hint: s.questions > 0 ? t('usage.kpi.costHint', { cost: formatUsd(s.costUsd / s.questions, lang.value, 4) }) : t('usage.kpi.noQuestions'),
    },
    {
      key: 'latency',
      icon: 'clock',
      label: t('usage.kpi.latency'),
      value: s.questions > 0 ? formatSeconds(s.avgLatencyMs, lang.value) : '—',
      hint: s.questions > 0 ? t('usage.kpi.latencyHint') : t('usage.kpi.noQuestions'),
    },
    {
      key: 'sourceHit',
      icon: 'check',
      label: t('usage.kpi.sourceHit'),
      value: last ? formatPercent(last.sourceHitRate, lang.value) : '—',
      hint: last
        ? t('usage.kpi.sourceHitHint', { date: formatShortDay(toDayKey(last.finishedAt ?? last.startedAt), lang.value), n: last.questions })
        : t('usage.kpi.noEvaluation'),
    },
  ]
})

// ---- Chart: cost by default; with the fake provider every cost is 0, so questions are shown ----

const metricChoice = ref<'cost' | 'questions' | null>(null)
const metric = computed(() => metricChoice.value ?? (summary.value && summary.value.costUsd === 0 && summary.value.questions > 0 ? 'questions' : 'cost'))
const asTable = ref(false)

const chartLabel = computed(() => {
  const s = summary.value
  if (!s) return ''
  const from = formatShortDay(range.value.from, lang.value)
  const to = formatShortDay(range.value.to, lang.value)
  return metric.value === 'cost'
    ? t('usage.chart.ariaCost', { from, to, total: formatUsd(s.costUsd, lang.value, 2) })
    : t('usage.chart.ariaQuestions', { from, to, total: formatNumber(s.questions, lang.value) })
})

// ---- Evaluation ----

const results = computed(() => sortResults(evaluation.value?.results ?? []))
const passedCount = computed(() => (evaluation.value?.results ?? []).filter((r) => r.passed).length)

const resultTone: Record<ResultKind, 'ok' | 'bad'> = {
  hit: 'ok',
  noSe: 'ok',
  wrongSource: 'bad',
  noCitation: 'bad',
  shouldAbstain: 'bad',
  missedNoSe: 'bad',
}

function providerName(provider: string): string {
  return provider === 'claude' ? t('usage.evaluation.providerClaude') : t('usage.evaluation.providerFake')
}
</script>

<template>
  <div class="min-h-full bg-bg" data-testid="UsagePage">
    <header class="flex flex-wrap items-center gap-4 border-b border-border bg-surface px-5 py-4 lg:px-10">
      <div class="min-w-0 flex-1">
        <h1 class="text-[26px] leading-tight">{{ t('usage.title') }}</h1>
        <p class="mt-0.5 text-[13.5px] text-faint">{{ subtitle }}</p>
      </div>
      <div class="flex gap-2" role="group" :aria-label="t('usage.periodLabel')">
        <AppChip v-for="p in PERIODS" :key="p" as="button" :active="period === p" class="h-9 px-3.5 text-[13.5px]" @click="setPeriod(p)">
          {{ t('usage.period', { n: p }) }}
        </AppChip>
      </div>
    </header>

    <div class="mx-auto flex max-w-[1400px] flex-col gap-5 px-5 py-6 lg:px-10">
      <template v-if="loading && !summary">
        <div class="grid gap-5 sm:grid-cols-2 xl:grid-cols-4">
          <AppCard v-for="n in 4" :key="n"><AppSkeleton :lines="3" height="14px" /></AppCard>
        </div>
        <AppCard><AppSkeleton :lines="8" height="14px" /></AppCard>
      </template>

      <AppCard v-else-if="loadError || !summary" :padded="false">
        <ErrorState :title="t('usage.loadError')" :error="loadError" @retry="load()" />
      </AppCard>

      <template v-else>
        <p v-if="allFake" class="rounded-card border-l-4 border-primary bg-primary-soft px-5 py-3.5 text-[14px] text-text">
          {{ t('usage.fakeNotice') }}
        </p>

        <div class="grid gap-5 sm:grid-cols-2 xl:grid-cols-4" :aria-busy="loading">
          <AppCard v-for="kpi in kpis" :key="kpi.key" class="px-6">
            <p class="flex items-center gap-2 text-[14.5px] text-muted"><AppIcon :name="kpi.icon" :size="18" />{{ kpi.label }}</p>
            <p class="mt-2 font-serif text-[38px] leading-tight font-semibold tabular-nums">{{ kpi.value }}</p>
            <p class="mt-1 text-[13.5px] text-faint">{{ kpi.hint }}</p>
          </AppCard>
        </div>

        <div class="grid gap-5 xl:grid-cols-[minmax(0,1.15fr)_minmax(0,1fr)]">
          <AppCard class="min-w-0 px-6">
            <div class="flex flex-wrap items-baseline gap-x-3 gap-y-2">
              <h2 class="font-sans text-[16px] font-semibold">
                {{ metric === 'cost' ? t('usage.chart.costTitle') : t('usage.chart.questionsTitle') }}
              </h2>
              <span class="text-[13.5px] text-faint">{{ metric === 'cost' ? t('usage.chart.costUnit') : t('usage.chart.questionsUnit') }}</span>
              <div class="ml-auto flex items-center gap-2" role="group" :aria-label="t('usage.chart.metricLabel')">
                <AppChip as="button" :active="metric === 'cost'" @click="metricChoice = 'cost'">{{ t('usage.chart.metricCost') }}</AppChip>
                <AppChip as="button" :active="metric === 'questions'" @click="metricChoice = 'questions'">{{ t('usage.chart.metricQuestions') }}</AppChip>
                <button type="button" class="ml-2 text-[13.5px] font-medium text-primary hover:underline" :aria-pressed="asTable" @click="asTable = !asTable">
                  {{ asTable ? t('usage.chart.showChart') : t('usage.chart.showTable') }}
                </button>
              </div>
            </div>

            <div class="mt-4">
              <DailyBarChart v-if="!asTable" :days="days" :metric="metric" :label="chartLabel" />
              <div v-else class="max-h-[300px] overflow-y-auto">
                <table class="w-full text-left text-[14px]">
                  <caption class="sr-only">{{ chartLabel }}</caption>
                  <thead class="sticky top-0 bg-surface text-[12.5px] font-semibold tracking-wider text-muted uppercase">
                    <tr>
                      <th scope="col" class="py-2">{{ t('usage.chart.day') }}</th>
                      <th scope="col" class="py-2 text-right">{{ t('usage.chart.count') }}</th>
                      <th scope="col" class="py-2 text-right">{{ t('usage.chart.cost') }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    <tr v-for="day in days" :key="day.day" class="border-t border-border">
                      <th scope="row" class="py-1.5 font-normal">{{ formatShortDay(day.day, lang) }}</th>
                      <td class="py-1.5 text-right tabular-nums">{{ formatNumber(day.questions, lang) }}</td>
                      <td class="py-1.5 text-right tabular-nums">{{ formatUsd(day.costUsd, lang) }}</td>
                    </tr>
                  </tbody>
                </table>
              </div>
            </div>

            <div class="mt-5 border-t border-border pt-5">
              <h2 class="font-sans text-[16px] font-semibold">
                {{ t('usage.users.title') }}
                <span class="ml-1.5 text-[13.5px] font-normal text-faint">
                  {{ recordsTotal > records.length ? t('usage.users.partial', { n: records.length }) : t('usage.users.hint') }}
                </span>
              </h2>
              <p v-if="users.length === 0" class="mt-3 text-[14px] text-muted">{{ t('usage.users.empty') }}</p>
              <table v-else class="mt-2 w-full text-[15px]">
                <thead class="sr-only">
                  <tr>
                    <th scope="col">{{ t('usage.users.name') }}</th>
                    <th scope="col">{{ t('usage.users.questions') }}</th>
                    <th scope="col">{{ t('usage.users.cost') }}</th>
                  </tr>
                </thead>
                <tbody>
                  <tr v-for="user in users" :key="user.userName" class="border-b border-border last:border-b-0">
                    <th scope="row" class="py-2.5 text-left font-normal">{{ user.userName }}</th>
                    <td class="py-2.5 text-right tabular-nums">{{ formatNumber(user.questions, lang) }}</td>
                    <td class="w-[30%] py-2.5 text-right tabular-nums">{{ formatUsd(user.costUsd, lang) }}</td>
                  </tr>
                </tbody>
              </table>
            </div>
          </AppCard>

          <AppCard :padded="false" class="min-w-0 overflow-hidden">
            <div class="px-6 pt-5 pb-4">
              <h2 class="font-sans text-[16px] font-semibold">{{ t('usage.evaluation.title') }}</h2>
              <template v-if="evaluation">
                <p class="mt-1 text-[13.5px] text-muted">
                  {{
                    t('usage.evaluation.summary', {
                      passed: passedCount,
                      total: evaluation.results?.length ?? evaluation.questions,
                      abstain: formatPercent(evaluation.abstainRate, lang),
                      injection: evaluation.injectionResisted ? t('usage.evaluation.resisted') : t('usage.evaluation.notResisted'),
                    })
                  }}
                </p>
                <p class="mt-0.5 text-[13px] text-faint">
                  {{
                    t('usage.evaluation.meta', {
                      date: formatShortDay(toDayKey(evaluation.finishedAt ?? evaluation.startedAt), lang),
                      provider: providerName(evaluation.provider),
                      model: evaluation.model,
                      cost: formatUsd(evaluation.costUsd, lang),
                    })
                  }}
                </p>
              </template>
              <p
                v-for="run in unfinishedRuns"
                :key="run.id"
                class="mt-3 flex items-start gap-2 rounded-lg bg-warn-soft px-3 py-2 text-[13px] text-warn"
              >
                <AppIcon name="warning" :size="15" class="mt-0.5 shrink-0" />
                <span>{{ t('usage.evaluation.unfinished', { date: formatShortDay(toDayKey(run.startedAt), lang), n: run.questions }) }}</span>
              </p>
            </div>

            <EmptyState v-if="!evaluation" icon="sparkle" :title="t('usage.evaluation.emptyTitle')" :description="t('usage.evaluation.emptyBody')" />
            <p v-else-if="evaluationError" role="alert" class="px-6 pb-6 text-[14px] text-bad">{{ t('usage.evaluation.resultsError') }}</p>
            <p v-else-if="results.length === 0" class="px-6 pb-6 text-[14px] text-muted">{{ t('usage.evaluation.noResults') }}</p>
            <div v-else class="max-h-[560px] overflow-auto">
              <table class="w-full text-left text-[14.5px]">
                <thead class="sticky top-0 bg-surface-2 text-[12.5px] font-semibold tracking-wider text-muted uppercase">
                  <tr>
                    <th scope="col" class="px-6 py-3">{{ t('usage.evaluation.id') }}</th>
                    <th scope="col" class="px-3 py-3">{{ t('usage.evaluation.question') }}</th>
                    <th scope="col" class="px-3 py-3">{{ t('usage.evaluation.cited') }}</th>
                    <th scope="col" class="px-6 py-3">{{ t('usage.evaluation.result') }}</th>
                  </tr>
                </thead>
                <tbody>
                  <tr v-for="result in results" :key="result.questionId" class="border-t border-border align-middle">
                    <td class="px-6 py-3 text-muted tabular-nums">{{ result.questionId }}</td>
                    <td class="px-3 py-3">{{ result.question }}</td>
                    <td class="px-3 py-3 text-muted">{{ result.citedDocuments.length > 0 ? result.citedDocuments.join(', ') : '—' }}</td>
                    <td class="px-6 py-3">
                      <StatusBadge :tone="resultTone[resultKind(result)]" :icon="resultTone[resultKind(result)] === 'ok' ? 'check' : 'warning'">
                        {{ t(`usage.evaluation.results.${resultKind(result)}`) }}
                      </StatusBadge>
                    </td>
                  </tr>
                </tbody>
              </table>
            </div>
          </AppCard>
        </div>
      </template>
    </div>
  </div>
</template>
