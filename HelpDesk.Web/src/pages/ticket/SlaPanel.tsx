import type { SlaState, Ticket } from '../../api/types'
import { formatDate } from '../../lib/labels'
import { formatDue, slaStateLabel, slaStateText } from '../../lib/sla'

function Row({ label, dueAt, doneAt, state }: { label: string; dueAt: string; doneAt: string | null; state: SlaState }) {
  const live = state === 'OnTrack' || state === 'AtRisk' || state === 'Breached'

  return (
    <div className="space-y-0.5">
      <div className="flex items-center justify-between gap-3">
        <dt className="text-muted">{label}</dt>
        <dd className={`font-medium ${slaStateText[state]}`}>{slaStateLabel[state]}</dd>
      </div>
      <div className="text-xs text-muted">
        {state === 'Paused' && <>Ждём ответа клиента, часы остановлены</>}
        {live && (
          <>
            до {formatDate(dueAt)}, {formatDue(dueAt)}
          </>
        )}
        {!live && state !== 'None' && doneAt && (
          <>
            {formatDate(doneAt)}, срок был {formatDate(dueAt)}
          </>
        )}
      </div>
    </div>
  )
}

export function SlaPanel({ ticket: t }: { ticket: Ticket }) {
  return (
    <section>
      <h2 className="section-title mb-3">Сроки (SLA)</h2>
      <dl className="space-y-3 text-sm">
        <Row label="Первый ответ" dueAt={t.firstResponseDueAt} doneAt={t.firstResponseAt} state={t.firstResponseSla} />
        <Row label="Решение" dueAt={t.resolutionDueAt} doneAt={t.resolvedAt} state={t.resolutionSla} />
      </dl>
    </section>
  )
}
