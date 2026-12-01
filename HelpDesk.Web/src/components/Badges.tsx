import type { TicketPriority, TicketStatus } from '../api/types'
import { priorityLabel, priorityStyle, statusLabel, statusStyle } from '../lib/labels'

const base = 'inline-block rounded-full px-2 py-0.5 text-xs font-medium'

export function StatusBadge({ status }: { status: TicketStatus }) {
  return <span className={`${base} ${statusStyle[status]}`}>{statusLabel[status]}</span>
}

export function PriorityBadge({ priority }: { priority: TicketPriority }) {
  return <span className={`${base} ${priorityStyle[priority]}`}>{priorityLabel[priority]}</span>
}