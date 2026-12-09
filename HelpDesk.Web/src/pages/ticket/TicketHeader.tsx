import type { Ticket } from '../../api/types'
import { Avatar } from '../../components/Avatar'
import { PriorityMark } from '../../components/Badges'
import { formatDate } from '../../lib/labels'

export function TicketHeader({ ticket }: { ticket: Ticket }) {
  return (
    <div>
      <h1 className="page-title">{ticket.subject}</h1>
      <div className="mt-2 flex flex-wrap items-center gap-x-5 gap-y-1.5 text-sm text-muted">
        <span className="inline-flex items-center gap-2">
          <Avatar name={ticket.authorName} size="sm" title={false} />
          {ticket.authorName || 'Автор неизвестен'}
        </span>
        <span>Создан {formatDate(ticket.createdAt)}</span>
        <PriorityMark priority={ticket.priority} label />
      </div>
    </div>
  )
}
