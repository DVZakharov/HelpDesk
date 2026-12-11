import type { SlaState, Ticket } from '../api/types'

export const slaStateLabel: Record<SlaState, string> = {
  None: '—',
  OnTrack: 'в срок',
  AtRisk: 'срок близко',
  Breached: 'просрочен',
  Met: 'выполнен',
  Missed: 'выполнен с опозданием',
  Paused: 'на паузе',
}

export const slaStateText: Record<SlaState, string> = {
  None: 'text-muted',
  OnTrack: 'text-muted',
  AtRisk: 'text-st-progress',
  Breached: 'text-pr-urgent',
  Met: 'text-st-resolved',
  Missed: 'text-pr-high',
  Paused: 'text-st-waiting',
}

const MINUTE = 60_000
const HOUR = 60 * MINUTE
const DAY = 24 * HOUR

export function formatSpan(ms: number) {
  const abs = Math.abs(ms)
  if (abs < HOUR) return `${Math.max(1, Math.round(abs / MINUTE))} мин`
  if (abs < 2 * DAY) return `${Math.round(abs / HOUR)} ч`
  return `${Math.round(abs / DAY)} дн.`
}

export function formatDue(dueIso: string, now = Date.now()) {
  const left = new Date(dueIso).getTime() - now
  return left >= 0 ? `через ${formatSpan(left)}` : `просрочено на ${formatSpan(left)}`
}

export type SlaFlagInfo = { level: 'breached' | 'atRisk'; text: string }

export function slaFlag(t: Ticket): SlaFlagInfo | null {
  if (t.status === 'Closed' || t.status === 'Resolved') return null

  if (t.firstResponseSla === 'Breached') return { level: 'breached', text: 'Нет ответа в срок' }
  if (t.resolutionSla === 'Breached') return { level: 'breached', text: 'Решение просрочено' }
  if (t.firstResponseSla === 'AtRisk') return { level: 'atRisk', text: 'Скоро срок ответа' }
  if (t.resolutionSla === 'AtRisk') return { level: 'atRisk', text: 'Скоро срок решения' }
  return null
}
