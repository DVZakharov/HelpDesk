import type { TicketPriority, TicketStatus } from '../api/types'
import { priorityLabel, priorityLevel, statusLabel } from '../lib/labels'

const statusDot: Record<TicketStatus, string> = {
  Open: 'bg-st-open',
  InProgress: 'bg-st-progress',
  Resolved: 'bg-st-resolved',
  Closed: 'bg-st-closed',
}

const statusText: Record<TicketStatus, string> = {
  Open: 'text-st-open',
  InProgress: 'text-st-progress',
  Resolved: 'text-st-resolved',
  Closed: 'text-st-closed',
}

// Статус: цветная точка и подпись цветом статуса
export function StatusBadge({ status }: { status: TicketStatus }) {
  return (
    <span className={`inline-flex items-center gap-1.5 text-sm font-medium ${statusText[status]}`}>
      <span className={`h-2 w-2 rounded-full ${statusDot[status]}`} aria-hidden="true" />
      {statusLabel[status]}
    </span>
  )
}

const priorityColor: Record<TicketPriority, string> = {
  Low: 'bg-pr-low',
  Normal: 'bg-pr-normal',
  High: 'bg-pr-high',
  Urgent: 'bg-pr-urgent',
}

const priorityText: Record<TicketPriority, string> = {
  Low: 'text-pr-low',
  Normal: 'text-muted',
  High: 'text-pr-high',
  Urgent: 'text-pr-urgent',
}

// Приоритет как индикатор уровня: чем выше приоритет, тем больше заполненных полос.
// Подпись нужна, чтобы уровень не зависел от цвета
export function PriorityMark({ priority, label = false }: { priority: TicketPriority; label?: boolean }) {
  const level = priorityLevel[priority]
  return (
    <span className={`inline-flex items-center gap-1.5 ${priorityText[priority]}`} title={priorityLabel[priority]}>
      <span className="flex h-4 items-end gap-0.5" aria-hidden="true">
        {[1, 2, 3, 4].map((i) => (
          <span
            key={i}
            style={{ height: `${25 + i * 18}%` }}
            className={`w-[3px] rounded-[1px] ${i <= level ? priorityColor[priority] : 'bg-line'}`}
          />
        ))}
      </span>
      {label ? <span className="text-sm">{priorityLabel[priority]}</span> : <span className="sr-only">{priorityLabel[priority]}</span>}
    </span>
  )
}

// Для обратной совместимости с местами, где нужна подпись рядом с индикатором
export function PriorityBadge({ priority }: { priority: TicketPriority }) {
  return <PriorityMark priority={priority} label />
}
