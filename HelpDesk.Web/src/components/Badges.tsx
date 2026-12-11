import type { TicketPriority, TicketStatus } from '../api/types'
import { priorityLabel, priorityLevel, statusLabel } from '../lib/labels'

const statusDot: Record<TicketStatus, string> = {
  Open: 'bg-st-open',
  InProgress: 'bg-st-progress',
  Waiting: 'bg-st-waiting',
  Resolved: 'bg-st-resolved',
  Closed: 'bg-st-closed',
}

const statusText: Record<TicketStatus, string> = {
  Open: 'text-st-open',
  InProgress: 'text-st-progress',
  Waiting: 'text-st-waiting',
  Resolved: 'text-st-resolved',
  Closed: 'text-st-closed',
}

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

export function PriorityBadge({ priority }: { priority: TicketPriority }) {
  return <PriorityMark priority={priority} label />
}
