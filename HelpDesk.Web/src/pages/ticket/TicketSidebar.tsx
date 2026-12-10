import type { HistoryItem, Member, Ticket } from '../../api/types'
import { Avatar } from '../../components/Avatar'
import { formatDate } from '../../lib/labels'
import { AssigneePanel } from './AssigneePanel'
import { PriorityPanel } from './PriorityPanel'
import { SlaPanel } from './SlaPanel'
import { TicketHistory } from './TicketHistory'

type Props = {
  ticket: Ticket
  isStaff: boolean
  agents: Member[]
  history: HistoryItem[] | undefined
}

export function TicketSidebar({ ticket: t, isStaff, agents, history }: Props) {
  const canManage = isStaff && t.status !== 'Closed'

  return (
    <aside className="min-w-0 space-y-6 lg:sticky lg:top-9 lg:self-start">
      <dl className="space-y-3 text-sm">
        <div className="flex items-center justify-between gap-3">
          <dt className="text-muted">Исполнитель</dt>
          <dd className="flex min-w-0 items-center gap-2">
            <Avatar name={t.assigneeName} size="sm" title={false} />
            <span className="truncate">{t.assigneeName ?? 'Не назначен'}</span>
          </dd>
        </div>
        <div className="flex items-center justify-between gap-3">
          <dt className="text-muted">Автор</dt>
          <dd className="truncate">{t.authorName || '—'}</dd>
        </div>
        <div className="flex items-center justify-between gap-3">
          <dt className="text-muted">Обновлён</dt>
          <dd>{formatDate(t.updatedAt)}</dd>
        </div>
      </dl>

      {isStaff && <SlaPanel ticket={t} />}

      {canManage && <AssigneePanel ticketId={t.id} assigneeId={t.assigneeId} agents={agents} />}
      {canManage && <PriorityPanel ticketId={t.id} priority={t.priority} />}

      <TicketHistory items={history} />
    </aside>
  )
}
