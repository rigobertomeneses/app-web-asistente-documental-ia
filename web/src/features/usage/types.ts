import type { EvaluationRun, UsageSummary } from '@/api/types'

// docs/api.md added `finishedAt` to EvaluationRun after the shared client was written. Until the
// shared type carries it, this feature reads it through these local shapes.

export interface EvaluationRunWithEnd extends EvaluationRun {
  /** null when the run stopped early (cost cap, error or cancel); such a run is never `lastEvaluation`. */
  finishedAt: string | null
}

export interface UsageSummaryWithEnd extends Omit<UsageSummary, 'lastEvaluation'> {
  lastEvaluation?: EvaluationRunWithEnd | null
}

export function isUnfinished(run: Pick<EvaluationRunWithEnd, 'finishedAt'>): boolean {
  return run.finishedAt === null || run.finishedAt === undefined
}
